namespace AscendantEmpire.Application.Options;

public class GameSettings
{
    public int MinimumPlayersPerGame { get; set; }
    public int MaximumPlayersPerGame { get; set; }
    public required BattleMapSettings BattleMapSettings { get; set; }
    public required TechnologySettings TechnologySettings { get; set; }
}

public class BattleMapSettings 
{
    public int MinimumBattleMapSize { get; set; }
    public int MaximumBattleMapSize { get; set; }
    public int DefaultBattleMapSize { get; set; }

    /// <summary>
    /// The step a battle map size must land on: every allowed size is a multiple of this.
    /// </summary>
    /// <remarks>
    /// Configured rather than fixed in code because it is the same kind of rule as the bounds beside it, and the New Game dialog builds its slider
    /// from all four together. Keep it a factor of both bounds, or the slider's top notch will be a size the save then refuses.
    /// </remarks>
    public int BattleMapSizeIncrement { get; set; }

    /// <summary>
    /// How many battle tiles a Unit sees for each point of its Sight, before its height is added.
    /// </summary>
    public int BattlefieldSightMultiplier { get; set; }

    /// <summary>
    /// Everything wrong with a battle map size, or nothing when it is allowed.
    /// </summary>
    /// <remarks>
    /// Every fault is reported, so that a size which is both out of range and off the step is not sent back for a second refusal.
    /// </remarks>
    /// <param name="size">The size asked for.</param>
    /// <param name="propertyName">What the caller's request calls the size, for the messages.</param>
    public IEnumerable<string> GetSizeErrors(int size, string propertyName)
    {
        if (size < MinimumBattleMapSize || size > MaximumBattleMapSize)
        {
            yield return $"{propertyName} must be between {MinimumBattleMapSize} and {MaximumBattleMapSize}.";
        }

        // A section that omits the increment binds it to zero, which cannot be divided by.
        if (BattleMapSizeIncrement > 0 && size % BattleMapSizeIncrement != 0)
        {
            yield return $"{propertyName} must be divisible by {BattleMapSizeIncrement}.";
        }
    }
}

public class TechnologySettings
{
    public int BaseResearchPoints { get; set; }
    public long TechnologySpeedMultiplierPercent { get; set; }
    public long TechnologyFuzzinessPercent { get; set; }
}
