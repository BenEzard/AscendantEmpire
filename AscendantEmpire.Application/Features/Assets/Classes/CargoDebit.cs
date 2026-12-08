namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// One quantity of one Asset leaving a Force's cargo.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately not an <see cref="AssetExpense"/>. That is spent out of whatever the Player holds, routed by storage scope and spread by levelling across a
/// network; this names one hold and takes what is in it, because handing cargo to another Force or throwing it away is not an Empire paying for something.
/// </para>
/// <para><see cref="RawQuantity"/> is scaled by <c>ScaledAmount.Scale</c>, like every other amount in the game.</para>
/// </remarks>
internal sealed record CargoDebit(int AssetId, long RawQuantity);
