namespace OptimalWeapons.Domain;

public enum SwapActionKind
{
    EquipFromShelf = 0,
    EquipFromGround = 1,
    EquipFromInventory = 2,
    PairwiseSwap = 3,
}

/// <summary>An acquisition or atomic exchange that keeps existing equipment until the replacement is ready.</summary>
/// <param name="Kind">The source of the replacement or an equipped exchange.</param>
/// <param name="PrimaryPawnId">The pawn receiving the target weapon.</param>
/// <param name="TargetWeaponId">The weapon the primary pawn will equip.</param>
/// <param name="SecondaryPawnId">The swap partner or inventory holder, including the primary pawn for own inventory.</param>
/// <param name="SecondaryTargetWeaponId">The weapon the swap partner will receive from the primary pawn.</param>
/// <param name="IsCycleBreakBuffer">Whether the shelf weapon is a temporary replacement to open a cycle.</param>
public sealed record SwapAction(
    SwapActionKind Kind,
    int PrimaryPawnId,
    int TargetWeaponId,
    int? SecondaryPawnId = null,
    int? SecondaryTargetWeaponId = null,
    bool IsCycleBreakBuffer = false);
