using System.Diagnostics;

namespace AscendantEmpire.Application.Common;

/// <summary>
/// The shared source for spans that time the application's own operations.
/// </summary>
/// <remarks>
/// Only Development listens to it. Elsewhere <see cref="ActivitySource.StartActivity(string, ActivityKind)"/> returns null, so a span costs next to nothing.
/// </remarks>
public static class ApplicationTelemetry
{
    public const string SOURCE_NAME = "AscendantEmpire";

    public static readonly ActivitySource Source = new(SOURCE_NAME);
}
