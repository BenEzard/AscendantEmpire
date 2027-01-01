using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>Part of a Unit in a split, or the whole of it when it is not cut.</summary>
/// <param name="KeepsOriginal">Whether this is the part the existing Unit becomes. Every other part becomes a new Unit.</param>
internal sealed record UnitPiece(int UnitInstanceId, int Size, bool KeepsOriginal);

/// <summary>The troops a <see cref="UnitPiece"/> comes away with.</summary>
internal sealed record PieceTroops(int Healthy, int Injured);

/// <summary>
/// How a Unit, commissioned or unled, may be cut into pieces when its Force is split, and how its troops are shared between them.
/// </summary>
/// <remarks>
/// The rules are in <c>docs/design/units/military-organisation.md</c>, "Splitting and merging". The split dialog previews the same division on the client.
/// </remarks>
internal static class UnitDivisionRules
{
    /// <summary>The size a Unit's pieces have to add up to.</summary>
    /// <remarks>
    /// A commissioned Unit keeps its formations through losses, so it is measured at full strength. An unled one is cut into full base groups of the troops it has left.
    /// </remarks>
    public static int GetSize(UnitInstance unit, Tag? organisationTag)
    {
        return IsUnled(organisationTag) ? unit.HealthyCount + unit.InjuredCount : unit.InitialStrength;
    }

    /// <summary>Whether a commissioned Unit of this size has formations that can be cut from it.</summary>
    /// <remarks>A Unit may be larger than every tier, and is then several of the largest formation.</remarks>
    /// <param name="tierSizes">The troops in one formation of each tier the Player may field.</param>
    public static bool HasSeveralFormations(int size, IReadOnlyCollection<int> tierSizes)
    {
        if (tierSizes.Count == 0)
        {
            return false;
        }

        int smallest = tierSizes.Min();

        return size > smallest && size % smallest == 0;
    }

    /// <summary>
    /// Joins the pieces of a Unit that share a group: all of them when it is unled, otherwise only with the piece that keeps the original.
    /// </summary>
    public static List<List<UnitPiece>> JoinPieces(IReadOnlyCollection<IReadOnlyCollection<UnitPiece>> groups, IReadOnlySet<int> unledUnitIds)
    {
        return [.. groups.Select(group => JoinGroup(group, unledUnitIds))];
    }

    /// <summary>
    /// Returns every problem with dividing a Unit into <paramref name="pieces"/>, or an empty list when the division is legal.
    /// </summary>
    /// <param name="pieces">All of the Unit's pieces across every group, already joined.</param>
    public static List<string> ValidatePieces(string unitName, int size, Tag? organisationTag, IReadOnlyCollection<int> tierSizes, IReadOnlyList<UnitPiece> pieces)
    {
        List<string> errors = [];

        if (pieces.Sum(piece => piece.Size) != size)
        {
            errors.Add($"The pieces of {unitName} must add up to its full size of {size}.");
        }

        if (pieces.Count(piece => piece.KeepsOriginal) != 1)
        {
            errors.Add($"Exactly one piece of {unitName} must keep the original unit.");
        }

        if (pieces.Count < UnledSplitRules.MINIMUM_DIVISIONS)
        {
            return errors;
        }

        if (IsUnled(organisationTag))
        {
            errors.AddRange(UnledSplitRules.ValidateGroupSizes(organisationTag, size, [.. pieces.Select(piece => piece.Size)]));
        }
        else if (HasSeveralFormations(size, tierSizes) == false)
        {
            errors.Add($"{unitName} does not fit your military organisation, so it can only move whole.");
        }
        else if (pieces.Any(piece => piece.Size % tierSizes.Min() != 0))
        {
            errors.Add($"{unitName} can only be divided into formations of {tierSizes.Min()}.");
        }

        return errors;
    }

    /// <summary>
    /// Returns every problem with dividing a Unit, or a piece of one, for the length of a battle, or an empty list when the division is legal.
    /// </summary>
    /// <param name="troops">What each of the pieces would come away with, in the same order.</param>
    public static List<string> ValidateBattlePieces(
        string unitName,
        int size,
        Tag? organisationTag,
        IReadOnlyCollection<int> tierSizes,
        IReadOnlyList<UnitPiece> pieces,
        IReadOnlyCollection<PieceTroops> troops)
    {
        if (pieces.Count > 1 && IsUnled(organisationTag))
        {
            return [$"{unitName} has no formations, so it can only move whole in a battle."];
        }

        // No piece is the original in a battle. The shared rules want one, so the first stands in for it.
        List<string> errors = ValidatePieces(unitName, size, organisationTag, tierSizes, [.. pieces.Select((piece, index) => piece with { KeepsOriginal = index == 0 })]);

        if (errors.Count == 0 && troops.Any(share => share.Healthy + share.Injured == 0))
        {
            errors.Add($"Too few of {unitName}'s troops are left to divide it that way.");
        }

        return errors;
    }

    /// <summary>Shares a Unit's troops between its pieces by size, one result for each piece in the order given.</summary>
    /// <remarks>
    /// The wounded are shared by each piece's troops rather than its size, or rounding could leave a piece with more wounded than troops.
    /// </remarks>
    public static List<PieceTroops> ShareTroops(IReadOnlyCollection<int> pieceSizes, int healthyCount, int injuredCount)
    {
        List<int> troops = UnledSplitRules.ApportionByLargestRemainder(pieceSizes, healthyCount + injuredCount);
        List<int> injured = UnledSplitRules.ApportionByLargestRemainder(troops, injuredCount);

        return [.. troops.Zip(injured, (pieceTroops, pieceInjured) => new PieceTroops(pieceTroops - pieceInjured, pieceInjured))];
    }

    private static List<UnitPiece> JoinGroup(IReadOnlyCollection<UnitPiece> group, IReadOnlySet<int> unledUnitIds)
    {
        return
        [
            .. group
                .GroupBy(piece => piece.UnitInstanceId)
                .SelectMany(pieces => unledUnitIds.Contains(pieces.Key) || pieces.Any(piece => piece.KeepsOriginal)
                    ? [new UnitPiece(pieces.Key, pieces.Sum(piece => piece.Size), pieces.Any(piece => piece.KeepsOriginal))]
                    : pieces.AsEnumerable())
        ];
    }

    private static bool IsUnled(Tag? organisationTag)
    {
        return organisationTag is { LeadershipModel: LeadershipModel.Unled };
    }
}
