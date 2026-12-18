using OptimalWeapons.Domain;

namespace OptimalWeapons.Tests;

internal static class EquipTriggerPolicyTests
{
    public static void HardBlocksTakePrecedence()
    {
        string[] blocks = ["drafted", "player forced", "mental state", "emergency", "protected work", "carrying"];
        for (int i = 0; i < blocks.Length; i++)
        {
            foreach (var activity in new[] { LowImportanceActivity.Cleaning, LowImportanceActivity.None })
            {
                var decision = EquipTriggerPolicy.Evaluate(
                    i == 0, i == 1, i == 2, i == 3, i == 4, i == 5, activity, 0f, AssignmentConfig.Defaults);
                TestRunner.Equal(EquipTriggerDecision.Blocked, decision, $"{blocks[i]} during {activity}");
            }
        }
    }

    public static void ActivityTogglesControlInterruption()
    {
        var defaults = AssignmentConfig.Defaults;
        (LowImportanceActivity Activity, AssignmentConfig Disabled)[] cases =
        [
            (LowImportanceActivity.Cleaning, defaults with { TriggerOnCleaning = false }),
            (LowImportanceActivity.Hauling, defaults with { TriggerOnHauling = false }),
            (LowImportanceActivity.GoingToBed, defaults with { TriggerOnGoingToBed = false }),
            (LowImportanceActivity.SocializingOrJoy, defaults with { TriggerOnSocializingOrJoy = false }),
            (LowImportanceActivity.IdleOrWandering, defaults with { TriggerOnIdleOrWandering = false }),
        ];
        foreach (var (activity, disabled) in cases)
        {
            TestRunner.Equal(EquipTriggerDecision.LowImportanceJob, Evaluate(activity, 0f, defaults),
                $"{activity} takes precedence over a valid detour");
            TestRunner.Equal(EquipTriggerDecision.Blocked, Evaluate(activity, null, disabled),
                $"Disabled {activity} without a detour");
            TestRunner.Equal(EquipTriggerDecision.BoundedDetour, Evaluate(activity, 0f, disabled),
                $"Disabled {activity} with a valid detour");
        }
    }

    public static void DetourRespectsLimitsAndToggle()
    {
        var config = AssignmentConfig.Defaults with { MaxDetourCells = 8 };
        var activity = LowImportanceActivity.None;
        TestRunner.Equal(EquipTriggerDecision.BoundedDetour, Evaluate(activity, 0f, config), "Zero-cell detour");
        TestRunner.Equal(EquipTriggerDecision.BoundedDetour, Evaluate(activity, 8f, config), "Detour at the limit");
        TestRunner.Equal(EquipTriggerDecision.Blocked, Evaluate(activity, 8.01f, config), "Detour beyond the limit");
        TestRunner.Equal(EquipTriggerDecision.Blocked, Evaluate(activity, null, config), "No detour available");
        TestRunner.Equal(EquipTriggerDecision.Blocked,
            Evaluate(activity, 0f, config with { EnableBoundedDetour = false }), "Detour disabled");
        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f })
        {
            TestRunner.Equal(EquipTriggerDecision.Blocked, Evaluate(activity, invalid, config), $"Invalid detour {invalid}");
        }
    }

    public static void DetourDistanceRejectsInvalidInputs()
    {
        TestRunner.Equal(3f, EquipTriggerPolicy.ComputeDetourDistance(4f, 5f, 6f), "Added travel distance");
        TestRunner.Equal(0f, EquipTriggerPolicy.ComputeDetourDistance(2f, 2f, 5f), "Clamp negative result");
        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f })
        {
            TestRunner.Equal(float.PositiveInfinity, EquipTriggerPolicy.ComputeDetourDistance(invalid, 1f, 2f),
                $"Invalid distance to weapon {invalid}");
            TestRunner.Equal(float.PositiveInfinity, EquipTriggerPolicy.ComputeDetourDistance(1f, invalid, 2f),
                $"Invalid distance from weapon {invalid}");
            TestRunner.Equal(float.PositiveInfinity, EquipTriggerPolicy.ComputeDetourDistance(1f, 1f, invalid),
                $"Invalid direct distance {invalid}");
        }
    }

    private static EquipTriggerDecision Evaluate(LowImportanceActivity activity, float? detour, AssignmentConfig config) =>
        EquipTriggerPolicy.Evaluate(false, false, false, false, false, false, activity, detour, config);
}
