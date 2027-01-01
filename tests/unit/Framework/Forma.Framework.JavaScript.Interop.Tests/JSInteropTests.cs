namespace Forma.Framework.JavaScript.Interop.Tests;

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

using Xunit;

public sealed class JSInteropTests
{
    private const string Path = "./_content/forma/browser/scripts/behaviors/Probe.js";

    private static readonly Guid Owner = Guid.CreateVersion7();

    private static readonly JsonTypeInfo<Named> NamedType = (JsonTypeInfo<Named>)JsonSerializerOptions.Web.GetTypeInfo(typeof(Named));

    /// <summary>A value the attached instance answers.</summary>
    public sealed record Named(string Name, double Width = 0);

    public sealed class Attachment
    {
        [Fact]
        public async Task Should_report_an_attach_the_import_kept_from_running_and_log_the_import()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var js = FakeJSRuntime.Throwing(new JSDisconnectedException("The circuit is gone."));
            await using var probe = new Probe(CreateEnvironment(js, loggerFactory));

            // Act
            var attached = await probe.AttachAsync(default);

            // Assert — the attach goes through the attachments script, the one module .NET imports for it
            Assert.False(attached);
            Assert.False(probe.IsAttached);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("circuit dropped while importing", entry.Message, StringComparison.Ordinal);
                Assert.Contains(FakeAttachments.ModulePath, entry.Message, StringComparison.Ordinal);
                Assert.Contains(Owner.ToString(), entry.Message, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_report_an_attach_that_threw_and_log_it_by_name()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? throw new JSException("target is not an element") : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));

            // Act
            var attached = await probe.AttachAsync(default);

            // Assert
            Assert.False(attached);
            Assert.False(probe.IsAttached);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("attach", entry.Message, StringComparison.Ordinal);
                Assert.Contains("threw", entry.Message, StringComparison.Ordinal);
                Assert.Contains(Path, entry.Message, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_release_the_instance_an_attach_gets_once_the_disposal_overtook_it()
        {
            // Arrange — an attach still waiting on the script as the wrapper is disposed
            await using var moduleReference = new RecordingJSObjectReference((_, _) => null);
            moduleReference.Recorder.Hold("attach");
            await using var probe = new Probe(CreateEnvironment(CreateImporting(moduleReference)));
            var attaching = probe.AttachAsync(default).AsTask();
            await probe.DisposeAsync();
            await using var instance = new RecordingJSObjectReference((_, _) => null);

            // Act
            Assert.Single(moduleReference.Recorder.GetCalls("attach")).Complete(instance);

            // Assert
            Assert.False(await attaching);
            Assert.False(probe.IsAttached);
            Assert.Single(instance.Recorder.GetCalls("dispose"));
            Assert.Equal(1, instance.DisposalCount);
        }

        [Fact]
        public async Task Should_release_the_instance_an_attach_gets_once_a_detach_overtook_it()
        {
            // Arrange — an attach still waiting on the script as the wrapper detaches
            await using var moduleReference = new RecordingJSObjectReference((_, _) => null);
            moduleReference.Recorder.Hold("attach");
            await using var probe = new Probe(CreateEnvironment(CreateImporting(moduleReference)));
            var attaching = probe.AttachAsync(default).AsTask();
            await probe.DetachAsync();
            await using var instance = new RecordingJSObjectReference((_, _) => null);

            // Act
            Assert.Single(moduleReference.Recorder.GetCalls("attach")).Complete(instance);

            // Assert
            Assert.False(await attaching);
            Assert.False(probe.IsAttached);
            Assert.Equal(1, instance.DisposalCount);
        }

        [Fact]
        public async Task Should_keep_the_later_of_two_attaches_and_release_the_earlier_answering_last()
        {
            // Arrange — two attaches in flight, the earlier answering after the later
            await using var moduleReference = new RecordingJSObjectReference((_, _) => null);
            moduleReference.Recorder.Hold("attach");
            await using var probe = new Probe(CreateEnvironment(CreateImporting(moduleReference)));
            var earlier = probe.AttachAsync(default).AsTask();
            var later = probe.AttachAsync(default).AsTask();
            var calls = moduleReference.Recorder.GetCalls("attach");
            await using var earlierInstance = new RecordingJSObjectReference((_, _) => null);
            await using var laterInstance = new RecordingJSObjectReference((_, _) => null);
            calls[1].Complete(laterInstance);

            // Act
            calls[0].Complete(earlierInstance);

            // Assert
            Assert.True(await later);
            Assert.False(await earlier);
            Assert.True(probe.IsAttached);
            Assert.Equal(1, earlierInstance.DisposalCount);
            Assert.Equal(0, laterInstance.DisposalCount);
        }

        [Fact]
        public async Task Should_attach_on_a_later_attempt_once_the_import_failed()
        {
            // Arrange — a module that could not be fetched once
            var imports = 0;
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? new FakeJSObjectReference((_, _) => null) : null);
            var js = new FakeJSRuntime((_, _) => ++imports == 1 ? throw new JSException("Failed to fetch dynamically imported module") : moduleReference);
            await using var probe = new Probe(CreateEnvironment(js));
            Assert.False(await probe.AttachAsync(default));

            // Act
            var attached = await probe.AttachAsync(default);

            // Assert
            Assert.True(attached);
            Assert.True(probe.IsAttached);
        }
    }

    public sealed class Calls
    {
        [Fact]
        public async Task Should_report_a_call_before_attaching_without_logging()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var moduleReference = new FakeJSObjectReference((_, _) => null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));

            // Act
            var ran = await probe.MeasureAsync();

            // Assert
            Assert.False(ran);
            Assert.Empty(loggerFactory.Entries);
        }

        [Fact]
        public async Task Should_log_a_call_the_attached_instance_threw_at_debug()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "measure" ? throw new JSException("measure is not a function") : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            var ran = await probe.MeasureAsync();

            // Assert
            Assert.False(ran);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("measure", entry.Message, StringComparison.Ordinal);
                Assert.Contains(Path, entry.Message, StringComparison.Ordinal);
                Assert.Contains(Owner.ToString(), entry.Message, StringComparison.Ordinal);
            });
        }

        [Fact(Timeout = 10_000)]
        public async Task Should_end_a_call_the_browser_never_answers_as_the_runtime_s_timeout_ends_it()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new TimingOutJSObjectReference();
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            var ran = await probe.MeasureAsync().AsTask().WaitAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.False(ran);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Contains($"The call to measure in {Path} was canceled", entry.Message, StringComparison.Ordinal);
        }
    }

    public sealed class Answers
    {
        [Fact]
        public async Task Should_read_a_value_the_attached_instance_answers_inline_through_the_transfer()
        {
            // Arrange
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "read" ? InlineTransfer.Of(new { name = "Ada" }) : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference)));
            await probe.AttachAsync(default);

            // Act
            var value = await probe.ReadAsync();

            // Assert
            Assert.Equal("Ada", value?.Name);
        }

        [Fact]
        public async Task Should_read_a_value_the_attached_instance_streams_past_the_budget_and_release_its_stream()
        {
            // Arrange
            var name = new string('a', 40_000);
            await using var stream = new FakeJSStreamReference(JsonSerializer.SerializeToUtf8Bytes(new { name }));
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "read" ? new JSTransfer { Stream = stream } : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference)));
            await probe.AttachAsync(default);

            // Act
            var value = await probe.ReadAsync();

            // Assert
            Assert.Multiple(
                () => Assert.Equal(name, value?.Name),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_answer_nothing_for_a_value_larger_than_the_environment_accepts_and_log_it_at_debug()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var stream = new FakeJSStreamReference([], length: JSTransferOptions.Default.MaximumLength + 1);
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "read" ? new JSTransfer { Stream = stream } : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            var value = await probe.ReadAsync();

            // Assert
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.Null(value),
                () => Assert.True(stream.IsDisposed),
                () => Assert.Equal(LogLevel.Debug, entry.Level),
                () => Assert.Contains("read", entry.Message, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_read_what_the_attached_instance_answers_as_its_caller_s_type()
        {
            // Arrange
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "name" ? new Named("Ada", 12) : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference)));
            await probe.AttachAsync(default);

            // Act
            var value = await probe.NameAsync();

            // Assert
            Assert.Equal(new Named("Ada", 12), value);
        }

        [Theory]
        [InlineData("""{ "name": "Ada", "width": 1e400 }""")]
        [InlineData("""{ "name": "Ada", "width": "-Infinity" }""")]
        [InlineData("""{ "name": 4 }""")]
        public async Task Should_refuse_an_answer_that_is_not_its_caller_s_type_and_log_it_at_debug(string json)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "name" ? InteropAnswer.Parse(json) : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            var value = await probe.NameAsync();

            // Assert
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.Null(value),
                () => Assert.Equal(LogLevel.Debug, entry.Level),
                () => Assert.Contains("was refused", entry.Message, StringComparison.Ordinal),
                () => Assert.Contains("name", entry.Message, StringComparison.Ordinal));
        }
    }

    public sealed class Detachment
    {
        [Fact]
        public async Task Should_end_a_call_still_in_flight_as_the_attachment_is_released_without_logging()
        {
            // Arrange — a call a reloaded page never answers, as Blazor Hybrid leaves one pending
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new RecordingJSObjectReference((_, _) => null);
            handle.Recorder.Hold("measure");
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);
            var measuring = probe.MeasureAsync().AsTask();

            // Act
            await probe.DetachAsync();

            // Assert
            var isEndedAtOnce = measuring.IsCompleted;
            Assert.True(isEndedAtOnce);
            Assert.False(await measuring);
            Assert.DoesNotContain(loggerFactory.Entries, entry => entry.Message.Contains("measure", StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_log_a_dispose_the_runtime_canceled_at_debug()
        {
            // Arrange — as the runtime cancels the calls of a circuit that ends while its components are disposed
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "dispose" ? throw new TaskCanceledException() : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            await probe.DetachAsync();

            // Assert — the browser disposes the instance as it releases it
            Assert.False(probe.IsAttached);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("call to release", entry.Message, StringComparison.Ordinal);
                Assert.Contains(Path, entry.Message, StringComparison.Ordinal);
                Assert.Contains("was canceled", entry.Message, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_log_a_dispose_the_circuit_dropped_under_at_debug()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "dispose" ? throw new JSDisconnectedException("The circuit is gone.") : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            await probe.DetachAsync();

            // Assert — the browser disposes the instance as it releases it
            Assert.False(probe.IsAttached);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("circuit dropped while calling release", entry.Message, StringComparison.Ordinal);
                Assert.Contains(Path, entry.Message, StringComparison.Ordinal);
                Assert.Contains(Owner.ToString(), entry.Message, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_release_the_instance_whose_script_failed_to_dispose()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((identifier, _) => identifier == "dispose" ? throw new JSException("The script's dispose failed.") : null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            await using var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.AttachAsync(default);

            // Act
            await probe.DetachAsync();

            // Assert
            Assert.Multiple(
                () => Assert.True(handle.IsDisposed),
                () => Assert.Equal(LogLevel.Debug, Assert.Single(loggerFactory.Entries).Level));
        }

        [Fact]
        public async Task Should_attach_nothing_once_disposed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var handle = new FakeJSObjectReference((_, _) => null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? handle : null);
            var probe = new Probe(CreateEnvironment(FakeJSRuntime.Importing(moduleReference), loggerFactory));
            await probe.DisposeAsync();

            // Act
            var isAttached = await probe.AttachAsync(default);

            // Assert
            Assert.Multiple(
                () => Assert.False(isAttached),
                () => Assert.False(probe.IsAttached),
                () => Assert.Empty(loggerFactory.Entries));
        }
    }

    public sealed class Reconnection
    {
        [Fact]
        public async Task Should_attach_again_an_attach_whose_answer_a_dropped_connection_lost_leaving_one_instance()
        {
            // Arrange — the browser made the instance, and the connection dropped before its answer came back
            await using var made = new RecordingJSObjectReference((_, _) => null);
            await using var remade = new RecordingJSObjectReference((_, _) => null);
            var instances = new Queue<RecordingJSObjectReference>([made, remade]);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instances.Dequeue() : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js));
            js.Attachments.LosesAnswers = true;
            var attaching = probe.AttachAsync(default).AsTask();
            js.Attachments.LosesAnswers = false;

            // Act
            JSConnection.Get(js).Renew();

            // Assert
            Assert.True(await attaching);
            Assert.True(await probe.MeasureAsync());
            Assert.Multiple(
                () => Assert.Single(made.Recorder.GetCalls("dispose")),
                () => Assert.Empty(remade.Recorder.GetCalls("dispose")),
                () => Assert.Single(remade.Recorder.GetCalls("measure")),
                () => Assert.Single(js.Attachments.Keys));
        }

        [Fact]
        public async Task Should_end_an_attach_whose_answer_a_closed_circuit_lost_without_attaching_again()
        {
            // Arrange — the browser made the instance, and the circuit closed before its answer came back
            await using var made = new RecordingJSObjectReference((_, _) => null);
            await using var remade = new RecordingJSObjectReference((_, _) => null);
            var instances = new Queue<RecordingJSObjectReference>([made, remade]);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instances.Dequeue() : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js));
            js.Attachments.LosesAnswers = true;
            var attaching = probe.AttachAsync(default).AsTask();
            js.Attachments.LosesAnswers = false;

            // Act
            JSConnection.Get(js).End();

            // Assert
            Assert.False(await attaching);
            Assert.False(probe.IsAttached);
            Assert.Equal([remade], instances);
        }

        [Fact]
        public async Task Should_attach_again_an_attach_a_dropped_connection_kept_from_the_browser()
        {
            // Arrange — the attach was lost on its way to the browser
            await using var instance = new RecordingJSObjectReference((_, _) => null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instance : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js));
            js.Attachments.LosesCalls = true;
            var attaching = probe.AttachAsync(default).AsTask();
            js.Attachments.LosesCalls = false;

            // Act
            JSConnection.Get(js).Renew();

            // Assert
            Assert.True(await attaching);
            Assert.True(probe.IsAttached);
            Assert.Single(js.Attachments.Keys);
        }

        [Fact(Timeout = 10_000)]
        public async Task Should_end_the_release_of_its_instance_a_dropped_connection_cut_short_and_log_it_at_debug()
        {
            // Arrange — the instance's reference still being released as the connection comes back
            using var loggerFactory = new FakeLoggerFactory();
            await using var instance = new RecordingJSObjectReference((_, _) => null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instance : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js, loggerFactory));
            Assert.True(await probe.AttachAsync(default));
            instance.LosesDisposal = true;
            var detaching = probe.DetachAsync().AsTask();
            instance.LosesDisposal = false;

            // Act
            JSConnection.Get(js).Renew();

            // Assert
            await detaching.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Single(instance.Recorder.GetCalls("dispose"));
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("The call to dispose", entry.Message, StringComparison.Ordinal);
                Assert.Contains("cut short by a dropped connection", entry.Message, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_release_what_an_attach_a_dropped_connection_cut_short_made_once_a_detach_superseded_it()
        {
            // Arrange — the browser made the instance, its answer was lost, and the wrapper detached before the connection came back
            await using var instance = new RecordingJSObjectReference((_, _) => null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instance : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js));
            js.Attachments.LosesAnswers = true;
            var attaching = probe.AttachAsync(default).AsTask();
            js.Attachments.LosesAnswers = false;
            await probe.DetachAsync();

            // Act
            JSConnection.Get(js).Renew();

            // Assert
            Assert.False(await attaching);
            Assert.False(probe.IsAttached);
            Assert.Single(instance.Recorder.GetCalls("dispose"));
            Assert.Empty(js.Attachments.Keys);
        }

        [Fact]
        public async Task Should_send_again_a_release_a_dropped_connection_kept_from_the_browser()
        {
            // Arrange — an attached wrapper whose release was lost on its way to the browser
            await using var instance = new RecordingJSObjectReference((_, _) => null);
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instance : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js));
            Assert.True(await probe.AttachAsync(default));
            js.Attachments.LosesCalls = true;
            var detaching = probe.DetachAsync().AsTask();
            js.Attachments.LosesCalls = false;

            // Act
            JSConnection.Get(js).Renew();
            await detaching;

            // Assert
            Assert.Single(instance.Recorder.GetCalls("dispose"));
            Assert.Equal(1, instance.DisposalCount);
            Assert.Empty(js.Attachments.Keys);
        }

        [Fact]
        public async Task Should_report_a_call_a_dropped_connection_cut_short_without_sending_it_again_and_log_it_at_debug()
        {
            // Arrange — a call on the attached instance still in flight as the connection comes back
            using var loggerFactory = new FakeLoggerFactory();
            await using var instance = new RecordingJSObjectReference((_, _) => null);
            instance.Recorder.Hold("measure");
            await using var moduleReference = new FakeJSObjectReference((identifier, _) => identifier == "attach" ? instance : null);
            var js = CreateImporting(moduleReference);
            await using var probe = new Probe(CreateEnvironment(js, loggerFactory));
            Assert.True(await probe.AttachAsync(default));
            var measuring = probe.MeasureAsync().AsTask();

            // Act
            JSConnection.Get(js).Renew();

            // Assert
            Assert.False(await measuring);
            Assert.True(probe.IsAttached);
            Assert.Single(instance.Recorder.GetCalls("measure"));
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(() =>
            {
                Assert.Equal(LogLevel.Debug, entry.Level);
                Assert.Contains("cut short by a dropped connection", entry.Message, StringComparison.Ordinal);
                Assert.Contains("measure", entry.Message, StringComparison.Ordinal);
                Assert.Contains(Path, entry.Message, StringComparison.Ordinal);
            });
        }
    }

    private static JSEnvironment CreateEnvironment(IJSRuntime js, FakeLoggerFactory loggerFactory)
        => new(js, loggerFactory.CreateLogger("probe"), Owner);

    private static JSEnvironment CreateEnvironment(IJSRuntime js)
        => new(js, NullLogger.Instance, Owner);

    private static FakeJSRuntime CreateImporting(IJSObjectReference moduleReference)
        => new((identifier, _) => identifier == "import" ? moduleReference : throw new JSException($"'{identifier}' is not an import."));

    private sealed class Probe(IJSEnvironment js) : JSInterop(js, Path)
    {
        public ValueTask<bool> AttachAsync(ElementReference target)
            => AttachCoreAsync(target);

        public ValueTask<bool> MeasureAsync()
            => InvokeAsync("measure");

        public ValueTask<Named?> ReadAsync()
            => InvokeJsonAsync("read", NamedType);

        public ValueTask<Named?> NameAsync()
            => InvokeAsync("name", NamedType);
    }
}
