namespace AscendantEmpire.FrontendContracts.ForceOrders.SetMovementMode;

/// <summary>
/// What the Movement Mode picker has to say about Stealth for the caller's own selected Forces.
/// </summary>
public interface IMovementModeOptions
{
    /// <summary>
    /// Why Stealth cannot be chosen, in the words the order would refuse it with. Null when it can.
    /// </summary>
    string? StealthRefusal { get; }

    /// <summary>
    /// Whether a selected Force has already acted this Turn in a more visible mode, so Stealth will not hide it until its next Turn.
    /// </summary>
    bool IsStealthDelayed { get; }
}
