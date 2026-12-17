namespace Forma.Framework.Localization.Json;

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

using Forma.Framework.Localization.Files;

/// <summary>The JSON format a locale file is written in: an object whose text properties are entries and whose nested objects are sections.</summary>
public sealed class JsonLocaleFileFormat : ILocaleFileFormat, ILocaleFileInspector
{
    private const string UnreadableId = "Json.Unreadable";
    private const string NotObjectId = "Json.NotObject";
    private const string TrailingValueId = "Json.TrailingValue";
    private const string SharedNotObjectId = "Json.SharedNotObject";
    private const string SharedNestedId = "Json.SharedNested";
    private const string ValueNotTextId = "Json.ValueNotText";
    private const string ReservedShapeId = "Json.ReservedShape";

    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        AllowTrailingCommas = true,
        AllowMultipleValues = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <inheritdoc />
    public string Extension => ".json";

    /// <inheritdoc />
    /// <remarks>
    /// The file is read in one pass, and what it writes wrongly is reported once the pass ends, in this order: JSON that
    /// can't be read, a file that isn't an object, a value after the file's object, the entry declaring what the file is,
    /// then the first entry the file writes wrongly.
    /// </remarks>
    public LocaleFile Read(Stream stream, string fileName, string cultureName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentException.ThrowIfNullOrEmpty(cultureName);

        var buffer = ReadToEnd(stream, out var length);

        try
        {
            var findings = new Findings(fileName);
            LocaleSection? root;

            try
            {
                root = Parse(GetText(buffer, length), findings, default(SilentRecorder));
            }
            catch (JsonException exception)
            {
                throw new LocaleFileException(FormatUnreadable(fileName, exception), exception);
            }

            if (root is null)
            {
                throw new LocaleFileException(FormatNotObject(fileName));
            }

            if (findings.HasTrailingValue)
            {
                throw new LocaleFileException(FormatTrailingValue(fileName));
            }

            if (findings is { HasMarker: true, Marker: null })
            {
                throw new LocalizationMetadataException(LocalizationMetadata.CreateNotTextFinding(fileName, default).Message);
            }

            LocalizationMetadata.Validate(findings.Marker, fileName, cultureName);

            return findings.Problem is { } problem ? throw new LocaleFileException(problem) : new LocaleFile(root);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The file is parsed by the parser <see cref="Read"/> uses, recording each member and finding as the parser meets
    /// it. The findings are ranked as the read ranks them: JSON that can't be read, a file that isn't an object, a value
    /// after the file's object, the entry declaring what the file is, then the rest in the order the file writes them.
    /// </remarks>
    public LocaleFileInspection Inspect(Stream stream, string fileName, string? cultureName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrEmpty(fileName);

        if (cultureName is not null)
        {
            ArgumentException.ThrowIfNullOrEmpty(cultureName);
        }

        var buffer = ReadToEnd(stream, out var length);

        try
        {
            var findings = new Findings(fileName);
            var text = GetText(buffer, length);
            var builder = new InspectionBuilder(buffer, length - text.Length, text.Length);
            var ranked = new List<LocaleFileFinding>();
            LocaleSection? root = null;

            try
            {
                root = Parse(text, findings, new InspectingRecorder(builder));
            }
            catch (JsonException exception)
            {
                var stop = findings.UndecodableTextStart ?? builder.GetStopOffset(exception);
                builder.Stop(stop);
                ranked.Add(new(UnreadableId, LocaleFileFindingKind.Unreadable, RefusesFile: true, FormatUnreadable(fileName, exception), builder.GetSpan(stop, stop)));
            }

            var isComplete = ranked.Count == 0;
            if (isComplete)
            {
                if (root is null)
                {
                    ranked.Add(new(NotObjectId, LocaleFileFindingKind.Structure, RefusesFile: true, FormatNotObject(fileName), builder.RootSpan));
                }

                foreach (var trailing in builder.TrailingValues)
                {
                    ranked.Add(new(TrailingValueId, LocaleFileFindingKind.Structure, RefusesFile: true, FormatTrailingValue(fileName), trailing));
                }

                if (root is not null)
                {
                    if (findings is { HasMarker: true, Marker: null })
                    {
                        ranked.Add(LocalizationMetadata.CreateNotTextFinding(fileName, builder.MarkerSpan));
                    }
                    else
                    {
                        ranked.AddRange(LocalizationMetadata.Inspect(findings.Marker, fileName, cultureName, builder.MarkerSpan));
                    }

                    foreach (var repeated in builder.RepeatedMarkers)
                    {
                        ranked.Add(LocalizationMetadata.CreateRepeatedFinding(fileName, repeated));
                    }
                }
            }

            ranked.AddRange(builder.Findings);

            var isRefused = ranked.Exists(finding => finding.RefusesFile);
            var acceptance = isRefused ? LocaleFileAcceptance.Refused : cultureName is null ? LocaleFileAcceptance.CultureUnchecked : LocaleFileAcceptance.Accepted;

            return new(builder.Members, ranked, isComplete, acceptance, isRefused ? null : new LocaleFile(root!));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static LocaleSection? Parse<TRecorder>(ReadOnlySpan<byte> text, Findings findings, TRecorder recorder)
        where TRecorder : struct, IJsonLocaleRecorder
    {
        var reader = new Utf8JsonReader(text, ReaderOptions);
        reader.Read();

        var rootStart = reader.TokenStartIndex;
        LocaleSection? root = null;
        if (reader.TokenType == JsonTokenType.StartObject)
        {
            root = ReadSection(ref reader, findings, recorder, isRoot: true, isShared: false);
        }
        else
        {
            reader.Skip();
        }

        recorder.RecordRoot(rootStart, GetTokenEnd<TRecorder>(ref reader));

        // A value after the file's one value is read only to be rejected.
        while (reader.Read())
        {
            var start = reader.TokenStartIndex;
            reader.Skip();
            findings.HasTrailingValue = true;
            recorder.RecordTrailingValue(start, GetTokenEnd<TRecorder>(ref reader));
        }

        return root;
    }

    // A reserved name is matched as written, before any escape is removed from a key. Each section a shared section nests,
    // a shared one among them, is reported at its name as the parser meets it.
    private static LocaleSection ReadSection<TRecorder>(ref Utf8JsonReader reader, Findings findings, TRecorder recorder, bool isRoot, bool isShared)
        where TRecorder : struct, IJsonLocaleRecorder
    {
        var sections = new List<KeyValuePair<string, LocaleSection>>();
        var entries = new List<KeyValuePair<string, string?>>();
        var sharedEntries = new List<KeyValuePair<string, string?>>();

        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = ReadText(ref reader, findings);
            var nameStart = reader.TokenStartIndex;
            var nameEnd = GetTokenEnd<TRecorder>(ref reader);
            reader.Read();
            var valueStart = reader.TokenStartIndex;

            // Of two markers at the top level the last is the file's, and one that isn't text declares nothing and is no entry.
            if (name == LocalizationSchema.Marker && (isRoot || reader.TokenType == JsonTokenType.String))
            {
                var markerKind = GetValueKind(reader.TokenType);
                var markerText = markerKind == LocaleFileValueKind.Text ? ReadText(ref reader, findings) : null;
                reader.Skip();
                var markerEnd = GetTokenEnd<TRecorder>(ref reader);
                if (isRoot)
                {
                    findings.Marker = markerText;
                    findings.HasMarker = true;
                    recorder.RecordMarker(nameStart, nameEnd, valueStart, markerEnd);
                }

                recorder.RecordValue(name, name, markerKind, markerText, nameStart, nameEnd, valueStart, markerEnd);

                continue;
            }

            if (name == LocalizationSchema.SharedKey)
            {
                if (reader.TokenType != JsonTokenType.StartObject)
                {
                    var sharedText = reader.TokenType == JsonTokenType.String ? ReadText(ref reader, findings) : null;
                    reader.Skip();
                    recorder.RecordValue(name, name, GetValueKind(reader.TokenType), sharedText, nameStart, nameEnd, valueStart, GetTokenEnd<TRecorder>(ref reader));
                    Report(findings, recorder, SharedNotObjectId, LocaleFileFindingKind.Structure, $"'{findings.FileName}' gives '{name}' a value that is not an object.", valueStart, GetTokenEnd<TRecorder>(ref reader));

                    continue;
                }

                if (isShared)
                {
                    ReportSharedNested(findings, recorder, name, nameStart, nameEnd);
                }

                recorder.StartSection(name, name, nameStart, nameEnd, valueStart);
                var section = ReadSection(ref reader, findings, recorder, isRoot: false, isShared: true);
                recorder.EndSection(GetTokenEnd<TRecorder>(ref reader));

                sharedEntries.AddRange(section.Entries);

                continue;
            }

            var key = GetKey(name, findings, recorder, nameStart, nameEnd);

            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    if (isShared)
                    {
                        ReportSharedNested(findings, recorder, name, nameStart, nameEnd);
                    }

                    recorder.StartSection(name, key, nameStart, nameEnd, valueStart);
                    sections.Add(new(key, ReadSection(ref reader, findings, recorder, isRoot: false, isShared: false)));
                    recorder.EndSection(GetTokenEnd<TRecorder>(ref reader));
                    break;
                case JsonTokenType.String:
                    var text = ReadText(ref reader, findings);
                    entries.Add(new(key, text));
                    recorder.RecordValue(name, key, LocaleFileValueKind.Text, text, nameStart, nameEnd, valueStart, GetTokenEnd<TRecorder>(ref reader));
                    break;
                case JsonTokenType.Null:
                    entries.Add(new(key, null));
                    recorder.RecordValue(name, key, LocaleFileValueKind.Null, null, nameStart, nameEnd, valueStart, GetTokenEnd<TRecorder>(ref reader));
                    break;
                default:
                    reader.Skip();
                    recorder.RecordValue(name, key, LocaleFileValueKind.Other, null, nameStart, nameEnd, valueStart, GetTokenEnd<TRecorder>(ref reader));
                    Report(findings, recorder, ValueNotTextId, LocaleFileFindingKind.Structure, $"'{findings.FileName}' gives '{name}' a value that is not text.", valueStart, GetTokenEnd<TRecorder>(ref reader));
                    break;
            }
        }

        return new LocaleSection(sections, entries, sharedEntries);
    }

    // Text the reader can't decode, bytes that aren't UTF-8 or half a surrogate pair, stops the parse where the text starts.
    private static string ReadText(ref Utf8JsonReader reader, Findings findings)
    {
        try
        {
            return reader.GetString()!;
        }
        catch (InvalidOperationException exception)
        {
            findings.UndecodableTextStart = reader.TokenStartIndex;

            throw new JsonException(exception.Message, exception);
        }
    }

    private static string GetKey<TRecorder>(string name, Findings findings, TRecorder recorder, long nameStart, long nameEnd)
        where TRecorder : struct, IJsonLocaleRecorder
    {
        if (name.StartsWith(LocalizationSchema.EscapePrefix, StringComparison.Ordinal))
        {
            return LocalizationSchema.Unescape(name);
        }

        if (LocalizationSchema.IsReservedShape(name) && name is not (LocalizationSchema.Marker or LocalizationSchema.SharedKey))
        {
            Report(findings, recorder, ReservedShapeId, LocaleFileFindingKind.Unrecognized, $"'{findings.FileName}' names '{name}', which is shaped like a reserved entry the runtime does not define.", nameStart, nameEnd);
        }

        return name;
    }

    private static void ReportSharedNested<TRecorder>(Findings findings, TRecorder recorder, string name, long nameStart, long nameEnd)
        where TRecorder : struct, IJsonLocaleRecorder
        => Report(findings, recorder, SharedNestedId, LocaleFileFindingKind.Structure, $"'{findings.FileName}' nests '{name}' inside '{LocalizationSchema.SharedKey}', which holds entries alone.", nameStart, nameEnd);

    // What the read keeps of a finding is the first message; what the inspection keeps is every finding.
    private static void Report<TRecorder>(Findings findings, TRecorder recorder, string id, LocaleFileFindingKind kind, string message, long start, long end)
        where TRecorder : struct, IJsonLocaleRecorder
    {
        findings.Report(message);
        recorder.RecordFinding(id, kind, message, start, end);
    }

    private static LocaleFileValueKind GetValueKind(JsonTokenType tokenType)
        => tokenType switch
        {
            JsonTokenType.String => LocaleFileValueKind.Text,
            JsonTokenType.Null => LocaleFileValueKind.Null,
            _ => LocaleFileValueKind.Other,
        };

    // The offset just past the token the reader stands on, a string's closing quote, a container's closing bracket, for a
    // recorder that keeps places; the read's is given none, so it works none out.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long GetTokenEnd<TRecorder>(ref Utf8JsonReader reader)
        where TRecorder : struct, IJsonLocaleRecorder
        => !TRecorder.KeepsPlaces
            ? 0
            : reader.TokenType switch
            {
                JsonTokenType.None => reader.TokenStartIndex,
                JsonTokenType.String or JsonTokenType.PropertyName => reader.TokenStartIndex + reader.ValueSpan.Length + 2,
                JsonTokenType.EndObject or JsonTokenType.EndArray => reader.TokenStartIndex + 1,
                _ => reader.TokenStartIndex + reader.ValueSpan.Length,
            };

    private static string FormatUnreadable(string fileName, JsonException exception)
        => $"'{fileName}' is not readable JSON: {exception.Message}";

    private static string FormatNotObject(string fileName)
        => $"'{fileName}' is not a JSON object.";

    private static string FormatTrailingValue(string fileName)
        => $"'{fileName}' writes a value after its object, where a locale file holds one.";

    private static ReadOnlySpan<byte> GetText(byte[] buffer, int length)
    {
        var text = buffer.AsSpan(0, length);

        return text.StartsWith(Utf8Bom) ? text[Utf8Bom.Length..] : text;
    }

    // The stream is read whole into a pooled buffer, one byte longer than a seekable stream holds, so the read that finds
    // its end needs no larger one.
    private static byte[] ReadToEnd(Stream stream, out int length)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(stream.CanSeek ? (int)Math.Max(stream.Length - stream.Position, 0) + 1 : 4096);
        length = 0;

        try
        {
            int read;
            while ((read = stream.Read(buffer, length, buffer.Length - length)) > 0)
            {
                length += read;
                if (length == buffer.Length)
                {
                    var larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                    buffer.AsSpan(0, length).CopyTo(larger);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = larger;
                }
            }

            return buffer;
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(buffer);

            throw;
        }
    }

    private static ReadOnlySpan<byte> Utf8Bom
        => [0xEF, 0xBB, 0xBF];

    /// <summary>What reading a file found that is judged once the whole file is read: the entry declaring what the file is, a value after its object, and the first thing it writes wrongly.</summary>
    /// <param name="fileName">The name the file is reported by.</param>
    private sealed class Findings(string fileName)
    {
        /// <summary>The name the file is reported by.</summary>
        public string FileName
            => fileName;

        /// <summary>The text of the entry declaring what the file is.</summary>
        public string? Marker { get; set; }

        /// <summary>Whether the file writes the entry declaring what it is, text or another value.</summary>
        public bool HasMarker { get; set; }

        /// <summary>Whether the file writes a value after its object.</summary>
        public bool HasTrailingValue { get; set; }

        /// <summary>Where text the reader couldn't decode starts.</summary>
        public long? UndecodableTextStart { get; set; }

        /// <summary>The first thing the file writes wrongly.</summary>
        public string? Problem { get; private set; }

        /// <summary>Records what the file writes wrongly, keeping the first.</summary>
        /// <param name="problem">What the file writes wrongly.</param>
        public void Report(string problem)
            => Problem ??= problem;
    }

    /// <summary>What the parser tells about the file beyond what the read keeps, each place a byte offset into the file's text.</summary>
    private interface IJsonLocaleRecorder
    {
        /// <summary>Whether the recorder keeps where each thing is written.</summary>
        static abstract bool KeepsPlaces { get; }

        /// <summary>Records the file's one value.</summary>
        /// <param name="start">Where the value starts.</param>
        /// <param name="end">Where it ends.</param>
        void RecordRoot(long start, long end);

        /// <summary>Records a value the file writes after its one value.</summary>
        /// <param name="start">Where the value starts.</param>
        /// <param name="end">Where it ends.</param>
        void RecordTrailingValue(long start, long end);

        /// <summary>Records an entry at the top level declaring what the file is.</summary>
        /// <param name="nameStart">Where its name starts.</param>
        /// <param name="nameEnd">Where its name ends.</param>
        /// <param name="valueStart">Where its value starts.</param>
        /// <param name="valueEnd">Where its value ends.</param>
        void RecordMarker(long nameStart, long nameEnd, long valueStart, long valueEnd);

        /// <summary>Records a member that isn't a section.</summary>
        /// <param name="name">The name as decoded.</param>
        /// <param name="key">The name the runtime keys the member by.</param>
        /// <param name="kind">The kind of its value.</param>
        /// <param name="text">Its text, where it is text.</param>
        /// <param name="nameStart">Where its name starts.</param>
        /// <param name="nameEnd">Where its name ends.</param>
        /// <param name="valueStart">Where its value starts.</param>
        /// <param name="valueEnd">Where its value ends.</param>
        void RecordValue(string name, string key, LocaleFileValueKind kind, string? text, long nameStart, long nameEnd, long valueStart, long valueEnd);

        /// <summary>Records the start of a section, whose members follow until <see cref="EndSection"/>.</summary>
        /// <param name="name">The name as decoded.</param>
        /// <param name="key">The name the runtime keys the section by.</param>
        /// <param name="nameStart">Where its name starts.</param>
        /// <param name="nameEnd">Where its name ends.</param>
        /// <param name="valueStart">Where its body starts.</param>
        void StartSection(string name, string key, long nameStart, long nameEnd, long valueStart);

        /// <summary>Records the end of the section started last.</summary>
        /// <param name="valueEnd">Where its body ends.</param>
        void EndSection(long valueEnd);

        /// <summary>Records something the file writes wrongly, which the runtime refuses it for.</summary>
        /// <param name="id">The finding's identifier.</param>
        /// <param name="kind">What the finding is.</param>
        /// <param name="message">What is wrong.</param>
        /// <param name="start">Where it starts.</param>
        /// <param name="end">Where it ends.</param>
        void RecordFinding(string id, LocaleFileFindingKind kind, string message, long start, long end);
    }

    /// <summary>The read's recorder, which records nothing.</summary>
    private readonly struct SilentRecorder : IJsonLocaleRecorder
    {
        /// <inheritdoc />
        public static bool KeepsPlaces
            => false;

        /// <inheritdoc />
        public void RecordRoot(long start, long end)
        {
        }

        /// <inheritdoc />
        public void RecordTrailingValue(long start, long end)
        {
        }

        /// <inheritdoc />
        public void RecordMarker(long nameStart, long nameEnd, long valueStart, long valueEnd)
        {
        }

        /// <inheritdoc />
        public void RecordValue(string name, string key, LocaleFileValueKind kind, string? text, long nameStart, long nameEnd, long valueStart, long valueEnd)
        {
        }

        /// <inheritdoc />
        public void StartSection(string name, string key, long nameStart, long nameEnd, long valueStart)
        {
        }

        /// <inheritdoc />
        public void EndSection(long valueEnd)
        {
        }

        /// <inheritdoc />
        public void RecordFinding(string id, LocaleFileFindingKind kind, string message, long start, long end)
        {
        }
    }

    /// <summary>The inspection's recorder, which hands everything to the builder of the inspection.</summary>
    /// <param name="builder">The builder of the inspection.</param>
    private readonly struct InspectingRecorder(InspectionBuilder builder) : IJsonLocaleRecorder
    {
        /// <inheritdoc />
        public static bool KeepsPlaces
            => true;

        /// <inheritdoc />
        public void RecordRoot(long start, long end)
            => builder.RootSpan = builder.GetSpan(start, end);

        /// <inheritdoc />
        public void RecordTrailingValue(long start, long end)
            => builder.TrailingValues.Add(builder.GetSpan(start, end));

        /// <inheritdoc />
        public void RecordMarker(long nameStart, long nameEnd, long valueStart, long valueEnd)
            => builder.RecordMarker(builder.GetSpan(nameStart, nameEnd), builder.GetSpan(valueStart, valueEnd));

        /// <inheritdoc />
        public void RecordValue(string name, string key, LocaleFileValueKind kind, string? text, long nameStart, long nameEnd, long valueStart, long valueEnd)
            => builder.Add(new(name, key, kind, text, [], builder.GetSpan(nameStart, nameEnd), builder.GetSpan(valueStart, valueEnd)));

        /// <inheritdoc />
        public void StartSection(string name, string key, long nameStart, long nameEnd, long valueStart)
            => builder.StartSection(name, key, builder.GetSpan(nameStart, nameEnd), valueStart);

        /// <inheritdoc />
        public void EndSection(long valueEnd)
            => builder.EndSection(valueEnd);

        /// <inheritdoc />
        public void RecordFinding(string id, LocaleFileFindingKind kind, string message, long start, long end)
            => builder.Findings.Add(new(id, kind, RefusesFile: true, message, builder.GetSpan(start, end)));
    }

    /// <summary>Builds an inspection from what the parser records: the members as written, where each is, and the findings in the order met.</summary>
    private sealed class InspectionBuilder
    {
        private readonly byte[] _buffer;
        private readonly int _textStart;
        private readonly int _textLength;
        private readonly List<int> _lineStarts = [0];
        private readonly List<LocaleFileMember> _members = [];
        private readonly Stack<Frame> _frames = new();
        private LocaleFileSpan? _markerSpan;

        /// <summary>Creates a builder over the file's text.</summary>
        /// <param name="buffer">The buffer holding the file.</param>
        /// <param name="textStart">Where the file's text starts in the buffer, past any byte order mark.</param>
        /// <param name="textLength">The length of the file's text.</param>
        public InspectionBuilder(byte[] buffer, int textStart, int textLength)
        {
            _buffer = buffer;
            _textStart = textStart;
            _textLength = textLength;
            var text = buffer.AsSpan(textStart, textLength);
            for (var index = 0; index < text.Length; index++)
            {
                if (text[index] == (byte)'\n')
                {
                    _lineStarts.Add(index + 1);
                }
            }
        }

        /// <summary>The root's members.</summary>
        public IReadOnlyList<LocaleFileMember> Members
            => _members;

        /// <summary>Where the file's one value is written.</summary>
        public LocaleFileSpan RootSpan { get; set; }

        /// <summary>Where the value of the entry declaring what the file is is written, or the file's value where it writes none.</summary>
        public LocaleFileSpan MarkerSpan
            => _markerSpan ?? RootSpan;

        /// <summary>Where each entry declaring what the file is, after the first, is named.</summary>
        public List<LocaleFileSpan> RepeatedMarkers { get; } = [];

        /// <summary>Where each value after the file's one value is written.</summary>
        public List<LocaleFileSpan> TrailingValues { get; } = [];

        /// <summary>What the file writes wrongly, in the order the parser met it.</summary>
        public List<LocaleFileFinding> Findings { get; } = [];

        /// <summary>Records an entry at the top level declaring what the file is.</summary>
        /// <param name="nameSpan">Where its name is written.</param>
        /// <param name="valueSpan">Where its value is written.</param>
        public void RecordMarker(LocaleFileSpan nameSpan, LocaleFileSpan valueSpan)
        {
            if (_markerSpan is not null)
            {
                RepeatedMarkers.Add(nameSpan);
            }

            _markerSpan = valueSpan;
        }

        /// <summary>Adds a member to the section being read.</summary>
        /// <param name="member">The member.</param>
        public void Add(LocaleFileMember member)
            => (_frames.Count > 0 ? _frames.Peek().Members : _members).Add(member);

        /// <summary>Starts a section, whose members follow.</summary>
        /// <param name="name">The name as decoded.</param>
        /// <param name="key">The name the runtime keys the section by.</param>
        /// <param name="nameSpan">Where its name is written.</param>
        /// <param name="valueStart">Where its body starts.</param>
        public void StartSection(string name, string key, LocaleFileSpan nameSpan, long valueStart)
            => _frames.Push(new(name, key, nameSpan, valueStart, []));

        /// <summary>Ends the section started last, adding it to the one around it.</summary>
        /// <param name="valueEnd">Where its body ends.</param>
        public void EndSection(long valueEnd)
        {
            var frame = _frames.Pop();
            Add(new(frame.Name, frame.Key, LocaleFileValueKind.Section, null, frame.Members, frame.NameSpan, GetSpan(frame.ValueStart, valueEnd)));
        }

        /// <summary>Ends every section still open where parsing stopped.</summary>
        /// <param name="offset">Where parsing stopped.</param>
        public void Stop(long offset)
        {
            while (_frames.Count > 0)
            {
                EndSection(offset);
            }
        }

        /// <summary>The offset parsing stopped at, read from the reader's failure.</summary>
        /// <param name="exception">The reader's failure.</param>
        public long GetStopOffset(JsonException exception)
            => exception.LineNumber is { } line && line < _lineStarts.Count
                ? Math.Min(_lineStarts[(int)line] + (exception.BytePositionInLine ?? 0), _textLength)
                : _textLength;

        /// <summary>Where a range of the file's text is written.</summary>
        /// <param name="start">The offset of its first byte.</param>
        /// <param name="end">The offset just past its last byte.</param>
        public LocaleFileSpan GetSpan(long start, long end)
            => new(GetPosition(start), GetPosition(end));

        private LocaleFilePosition GetPosition(long offset)
        {
            var bounded = (int)Math.Clamp(offset, 0, _textLength);
            var line = _lineStarts.BinarySearch(bounded);
            line = line >= 0 ? line : ~line - 1;
            var lineStart = _lineStarts[line];

            return new(line + 1, Encoding.UTF8.GetCharCount(_buffer, _textStart + lineStart, bounded - lineStart) + 1);
        }

        /// <summary>A section being read: its name, where it is, and its members so far.</summary>
        /// <param name="Name">The name as decoded.</param>
        /// <param name="Key">The name the runtime keys it by.</param>
        /// <param name="NameSpan">Where its name is written.</param>
        /// <param name="ValueStart">Where its body starts.</param>
        /// <param name="Members">Its members so far.</param>
        private sealed record Frame(string Name, string Key, LocaleFileSpan NameSpan, long ValueStart, List<LocaleFileMember> Members);
    }
}
