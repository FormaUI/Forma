namespace Forma.Blazor.Authorization.BUnit.Tests.Support;

using Microsoft.AspNetCore.Authorization.Infrastructure;

/// <summary>The authorization data of a page open to a person whose level claim reaches <paramref name="level"/>.</summary>
/// <param name="level">The lowest level admitted.</param>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class MinimumLevelAttribute(int level) : Attribute, IAuthorizationRequirementData
{
    /// <summary>The lowest level admitted.</summary>
    public int Level { get; } = level;

    /// <inheritdoc />
    public IEnumerable<IAuthorizationRequirement> GetRequirements()
        => [new AssertionRequirement(context => context.User.FindFirst(People.LevelClaim) is { } claim && int.Parse(claim.Value, System.Globalization.CultureInfo.InvariantCulture) >= Level)];
}
