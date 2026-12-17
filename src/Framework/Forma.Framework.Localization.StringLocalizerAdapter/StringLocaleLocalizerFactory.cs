namespace Forma.Framework.Localization.StringLocalizerAdapter;

using System.Collections.Concurrent;

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

/// <summary>Forma's locale factory read through Microsoft's string localizer factory, one localizer for each source.</summary>
/// <param name="localeFactory">The factory the locales come from.</param>
/// <param name="loggerFactory">The factory of the logger a text using the syntax its key doesn't is reported through.</param>
internal sealed class StringLocaleLocalizerFactory(IStringLocaleFactory localeFactory, ILoggerFactory loggerFactory) : IStringLocalizerFactory
{
    private readonly ILogger _logger = loggerFactory.CreateLogger<StringLocaleLocalizer>();
    private readonly ConcurrentDictionary<Type, StringLocaleLocalizer> _localizersByType = new();
    private readonly ConcurrentDictionary<(string BaseName, string Location), StringLocaleLocalizer> _localizersByName = new();

    /// <inheritdoc />
    public IStringLocalizer Create(Type resourceSource)
    {
        ArgumentNullException.ThrowIfNull(resourceSource);

        return _localizersByType.GetOrAdd(resourceSource, static (type, owner) => new StringLocaleLocalizer(owner.LocaleFactory.Create(type), owner.Logger), (LocaleFactory: localeFactory, Logger: _logger));
    }

    /// <inheritdoc />
    public IStringLocalizer Create(string baseName, string location)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseName);
        ArgumentException.ThrowIfNullOrWhiteSpace(location);

        return _localizersByName.GetOrAdd((baseName, location), static (name, owner) => new StringLocaleLocalizer(owner.LocaleFactory.Create(name.BaseName, name.Location), owner.Logger), (LocaleFactory: localeFactory, Logger: _logger));
    }
}
