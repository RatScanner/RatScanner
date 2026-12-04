using RatScanner.FetchModels.TarkovTracker;
using RatScanner.TarkovDev.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using static RatScanner.TarkovDev.Json.Item;

namespace RatScanner;

/// <summary>
/// Where a task's item requirement stands relative to the player's actual progress.
/// Conservative by design: conditions RatScanner cannot evaluate preserve uncertainty.
/// </summary>
internal enum QuestGate {
	/// <summary>Task is complete/failed (or its progress entry was invalidated) — never counts.</summary>
	NotApplicable,

	/// <summary>All modeled gates are open; active vs available is decided with progress context.</summary>
	ApplicableNow,

	/// <summary>Gates open and the task shows progress — the requirement applies right now.</summary>
	ActiveNow,

	/// <summary>Gates open but the task was not started — it can be accepted/progressed now.</summary>
	AvailableNow,

	/// <summary>Locked behind a known gate (player level and/or prerequisite task).</summary>
	FutureKnown,

	/// <summary>
	/// Gated by a condition RatScanner cannot evaluate (trader loyalty level,
	/// faction when unknown, dialogue/Lightkeeper unlocks, story-chain counters
	/// the player has not reached).
	/// </summary>
	ConditionalUnknown,
}

/// <summary>Item needs for one scanned item, split by applicability bucket.</summary>
internal sealed record QuestNeedReport {
	public int ActiveNow { get; init; }
	public int AvailableNow { get; init; }
	public int FutureKnown { get; init; }
	public int ConditionalUnknown { get; init; }

	public int ActiveNowFir { get; init; }
	public int AvailableNowFir { get; init; }
	public int FutureKnownFir { get; init; }
	public int ConditionalUnknownFir { get; init; }

	/// <summary>Remaining giveItem/buildWeapon weapon needs per bucket (assembly unverifiable).</summary>
	public int ActiveWeaponHandIn { get; init; }
	public int AvailableWeaponHandIn { get; init; }
	public int FutureWeaponHandIn { get; init; }
	public int ConditionalWeaponHandIn { get; init; }

	/// <summary>Earliest known player level that unlocks a FutureKnown need, when known.</summary>
	public int? UnlockLevel { get; init; }

	/// <summary>Remaining needs in incomplete kappa-required tasks across all buckets.</summary>
	public int KappaTotal { get; init; }

	public int CurrentTotal => ActiveNow + AvailableNow;
	public int GrandTotal => ActiveNow + AvailableNow + FutureKnown + ConditionalUnknown;
	public bool Any => GrandTotal > 0;
	public int FirTotal => ActiveNowFir + AvailableNowFir + FutureKnownFir + ConditionalUnknownFir;
	public int WeaponHandInTotal =>
		ActiveWeaponHandIn + AvailableWeaponHandIn + FutureWeaponHandIn + ConditionalWeaponHandIn;
}

internal readonly record struct ObjectiveNeedBreakdown(
	int Total,
	int FoundInRaid,
	int NonFoundInRaid,
	int WeaponHandIn
);

/// <summary>
/// Classifies quest item requirements using only data sources RatScanner actually has:
/// entity progress (tasks + objectives + player level + faction from TarkovTracker) and
/// json.tarkov.dev task gates (prerequisite tasks, player level, faction, trader gates).
/// Player level, faction and trader standing can also come from the manual overrides in
/// the tracking settings. Every trader requirement the API sends is measured against
/// reported standing — "level" is the trader's loyalty tier, "reputation" the player's
/// standing with them — so both are settled rather than left open. Standing the player
/// has not reported, and gate kinds the API never spells out (dialogue, Lightkeeper,
/// story-chain counters), stay conditional rather than inflating "needed now" counts.
/// Timed unlocks are not a gate: a task whose prerequisites are met becomes available
/// when its delay elapses, so it is counted as available rather than uncertain.
/// </summary>
internal static class QuestNeedClassifier {
	private const string StatusActive = "active";
	private const string StatusComplete = "complete";
	private const string StatusFailed = "failed";

	// Collector-style event tasks are intentionally excluded from item needs.
	// Keep the single list here so current, future, conditional, and kappa totals
	// cannot drift apart.
	private static readonly HashSet<string> ExcludedTaskIds = new(StringComparer.Ordinal)
	{
		"61e6e5e0f5b9633f6719ed95",
		"61e6e60223374d168a4576a6",
		"61e6e621bfeab00251576265",
		"61e6e615eea2935bc018a2c5",
		"61e6e60c5ca3b3783662be27",
	};

	public static QuestNeedReport Classify(Item item, IReadOnlyList<TarkovTask> tasks, UserProgress progress, bool showNonFir) {
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(progress);

		var tasksById = TaskExtensions.GetTaskLookup();
		var chains = QuestChainIndex.Build(tasksById.Values);

		int active = 0,
			available = 0,
			future = 0,
			conditional = 0;
		int activeFir = 0,
			availableFir = 0,
			futureFir = 0,
			conditionalFir = 0;
		int activeWeapon = 0,
			availableWeapon = 0,
			futureWeapon = 0,
			conditionalWeapon = 0;
		int? unlockLevel = null;
		var kappa = 0;

		foreach (var task in tasks) {
			if (task.Id is not { Length: > 0 } taskId || ExcludedTaskIds.Contains(taskId))
				continue;

			// Recorded, non-invalid objective progress proves the player already
			// started this task. Unlock gates (trader standing, Lightkeeper
			// dialogue, active-only prerequisites) have therefore already been
			// crossed and must not demote a live need to uncertain.
			var taskShowsProgress = TaskShowsProgress(task, progress);
			var gate = ClassifyGate(task, tasksById, chains, progress, out var taskUnlockLevel);
			if (gate != QuestGate.NotApplicable && taskShowsProgress)
				gate = QuestGate.ActiveNow;
			if (gate == QuestGate.NotApplicable)
				continue;

			var need = GetObjectiveNeedBreakdown(
				item,
				task.Objectives,
				progress,
				showNonFir
			);
			if (need.Total <= 0)
				continue;

			if (task.KappaRequired == true)
				kappa += need.Total;

			if (gate == QuestGate.ApplicableNow)
				gate = QuestGate.AvailableNow;

			switch (gate) {
				case QuestGate.ActiveNow:
					active += need.Total;
					activeFir += need.FoundInRaid;
					activeWeapon += need.WeaponHandIn;
					break;
				case QuestGate.AvailableNow:
					available += need.Total;
					availableFir += need.FoundInRaid;
					availableWeapon += need.WeaponHandIn;
					break;
				case QuestGate.FutureKnown:
					future += need.Total;
					futureFir += need.FoundInRaid;
					futureWeapon += need.WeaponHandIn;
					if (taskUnlockLevel is int level)
						unlockLevel = unlockLevel is null ? level : Math.Min(unlockLevel.Value, level);
					break;
				case QuestGate.ConditionalUnknown:
					conditional += need.Total;
					conditionalFir += need.FoundInRaid;
					conditionalWeapon += need.WeaponHandIn;
					break;
				case QuestGate.NotApplicable:
					break;
				case QuestGate.ApplicableNow:
					break;
				default:
					break;
			}
		}

		return new QuestNeedReport {
			ActiveNow = active,
			AvailableNow = available,
			FutureKnown = future,
			ConditionalUnknown = conditional,
			ActiveNowFir = activeFir,
			AvailableNowFir = availableFir,
			FutureKnownFir = futureFir,
			ConditionalUnknownFir = conditionalFir,
			ActiveWeaponHandIn = activeWeapon,
			AvailableWeaponHandIn = availableWeapon,
			FutureWeaponHandIn = futureWeapon,
			ConditionalWeaponHandIn = conditionalWeapon,
			UnlockLevel = unlockLevel,
			KappaTotal = kappa,
		};
	}

	/// <summary>Gate evaluation without item context.</summary>
	internal static QuestGate ClassifyGate(
		TarkovTask task,
		IReadOnlyDictionary<string, TarkovTask> tasksById,
		QuestChainIndex chains,
		UserProgress progress,
		out int? unlockLevel
	) {
		unlockLevel = null;

		var entry = progress.Tasks.FirstOrDefault(p => p.Id == task.Id);
		if (entry is { Complete: true } or { Failed: true } or { Invalid: true })
			return QuestGate.NotApplicable;

		var conditional = false;
		var future = false;

		// Faction gate: evaluable when the tracker profile carries a faction.
		if (
			!string.IsNullOrEmpty(task.FactionName)
			&& !task.FactionName.Equals("Any", StringComparison.OrdinalIgnoreCase)
		) {
			if (string.IsNullOrEmpty(progress.PmcFaction))
				conditional = true;
			else if (!task.FactionName.Equals(progress.PmcFaction, StringComparison.OrdinalIgnoreCase))
				return QuestGate.NotApplicable;
		}

		if (task.TaskRequirements is { Count: > 0 }) {
			foreach (var prerequisite in task.TaskRequirements) {
				switch (PrerequisiteStatus(prerequisite, tasksById, progress)) {
					case PrerequisiteGate.Satisfied:
						continue;
					case PrerequisiteGate.MismatchedEndState:
						// The prerequisite ended (complete/failed) in a state the
						// requirement does not accept — this task can never unlock.
						return QuestGate.NotApplicable;
					case PrerequisiteGate.LockedByKnownGate:
						future = true;
						continue;
					case PrerequisiteGate.UnverifiableActiveState:
						break;
					default:
						// "active"-only prerequisites we cannot verify keep uncertainty.
						conditional = true;
						continue;
				}
			}
		}

		if (task.MinPlayerLevel > 1) {
			if (progress.PlayerLevel is int level) {
				if (level < task.MinPlayerLevel) {
					future = true;
					unlockLevel = task.MinPlayerLevel;
				}
			} else {
				conditional = true;
			}
		}

		// Trader gates. Both shapes the API sends are settled against reported
		// standing: "level" is the trader's loyalty tier, "reputation" is the
		// player's standing with them. Standing the player has reported decides
		// the gate either way — a requirement it fails is a closed gate, which is
		// knowledge, so it locks the task instead of leaving it uncertain.
		if (task.TraderRequirements is { Count: > 0 } requirements) {
			foreach (var requirement in requirements) {
				switch (TraderRequirementState(requirement, progress)) {
					case RequirementState.Met:
						continue;
					case RequirementState.Unmet:
						future = true;
						continue;
					default:
						conditional = true;
						continue;
				}
			}
		}

		// Requirements the API does not spell out. Chain counters are the one
		// channel that can be settled rather than guessed; a Lightkeeper flag
		// stays uncertain. Timed unlocks are not a gate: a task whose other
		// gates are open becomes available once its delay elapses, so it is
		// counted as available rather than uncertain.
		if (task.OtherRequirements is { Count: > 0 } others) {
			foreach (var requirement in others) {
				if (chains.Met(requirement, progress)) continue;
				conditional = true;
			}
		}

		if (task.LightkeeperRequired)
			conditional = true;

		// The known unmet gate is tested first on purpose. A task held back by a
		// level or a prerequisite is definitely out of reach right now, and that
		// is worth more to the player than "unknown" — which is what testing the
		// uncertainty first turned every partly-unmodelled task into, hiding
		// gates that could have been shown as locked.
		if (future) {
			return QuestGate.FutureKnown;
		} else if (conditional) {
			return QuestGate.ConditionalUnknown;
		} else {
			return QuestGate.ApplicableNow;
		}
	}

	/// <summary>Whether the requirement measures the trader's loyalty tier.</summary>
	private const string TraderLevelRequirement = "level";

	/// <summary>Whether the requirement measures the player's standing.</summary>
	private const string TraderReputationRequirement = "reputation";

	/// <summary>An unnamed requirement measuring a per-trader story-chain counter.</summary>
	private const string ChainCounterRequirement = "globalVariable";

	/// <summary>Whether an unnamed requirement measures a story-chain counter.</summary>
	internal static bool IsChainCounter(TaskOtherRequirement requirement) =>
		string.Equals(requirement.Type, ChainCounterRequirement, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Where a trader requirement stands against the player's reported standing.
	/// </summary>
	internal enum RequirementState {
		/// <summary>The gate passes, or nothing contradicts it passing.</summary>
		Met,

		/// <summary>Reported standing fails the comparison, so the gate is closed.</summary>
		Unmet,

		/// <summary>Cannot be settled either way.</summary>
		Unknown,
	}

	/// <summary>
	/// Whether a trader requirement the player's reported standing can settle
	/// actually passes.
	///
	/// Standing the player never reported counts as met rather than unknown: an
	/// unreported trader is not evidence that the gate is shut, and deciding
	/// "shut" would lock tasks the player can take. Reported standing settles it
	/// both ways, including as <see cref="RequirementState.Unmet"/> — that is the
	/// case worth keeping, because a gate the player is measurably short of is
	/// knowledge, not uncertainty.
	///
	/// A requirement names the trader whose standing it measures, which is not
	/// necessarily the trader handing the task out, so the lookup is by that field
	/// alone.
	/// </summary>
	private static RequirementState TraderRequirementState(TaskTraderRequirement requirement, UserProgress progress) {
		var isLevel = string.Equals(requirement.RequirementType, TraderLevelRequirement, StringComparison.OrdinalIgnoreCase);
		var isReputation = string.Equals(requirement.RequirementType, TraderReputationRequirement, StringComparison.OrdinalIgnoreCase);

		// A requirement type we do not model cannot be settled either way.
		if (!isLevel && !isReputation) {
			return RequirementState.Unknown;
		}

		var standing = progress.Traders?.FirstOrDefault(t =>
			string.Equals(t.Id, requirement.TraderId, StringComparison.OrdinalIgnoreCase));

		// Level is a whole loyalty tier, reputation is a fractional standing, so
		// the two are compared on their own scales rather than through one cast.
		if (isLevel) {
			if (standing?.Level is not int level) {
				return RequirementState.Met;
			}

			return Compare(level, requirement.CompareMethod, requirement.Value)
				? RequirementState.Met
				: RequirementState.Unmet;
		}

		if (standing?.Reputation is not double reputation) {
			return RequirementState.Met;
		}

		return Compare(reputation, requirement.CompareMethod, requirement.Value)
			? RequirementState.Met
			: RequirementState.Unmet;
	}

	/// <summary>
	/// Applies a requirement's comparison, treating an unrecognised method as
	/// unsatisfiable rather than as a pass.
	/// </summary>
	private static bool Compare(int value, string? compareMethod, int target) => Compare((double)value, compareMethod, target);

	/// <summary>
	/// The fractional form, used for reputation. A whole-number value compared
	/// here works out the same as the integer path, since the quest gates are
	/// themselves whole numbers.
	/// </summary>
	private static bool Compare(double value, string? compareMethod, int target) => compareMethod switch {
		">=" => value >= target,
		">" => value > target,
		"<=" => value <= target,
		"<" => value < target,
		"==" or "=" => value == target,
		_ => false,
	};

	private enum PrerequisiteGate {
		Satisfied,

		// Neither complete nor failed, and the requirement accepts an end state
		// → the task is locked behind a known, reachable prerequisite.
		LockedByKnownGate,

		// Neither complete nor failed, but the requirement only accepts an in-progress
		// ("active") prerequisite → not verifiable from tracker data.
		UnverifiableActiveState,

		// The prerequisite already ended in a state the requirement does not accept
		// → the task can never become available.
		MismatchedEndState,
	}

	private static PrerequisiteGate PrerequisiteStatus(
		TaskRequirement requirement,
		IReadOnlyDictionary<string, TarkovTask> tasksById,
		UserProgress progress
	) {
		if (requirement.Task is not { Length: > 0 } prereqId || requirement.Status is not { Count: > 0 } acceptedStatuses)
			return PrerequisiteGate.LockedByKnownGate;

		var entry = progress.Tasks.FirstOrDefault(p => p.Id == prereqId);
		var complete = entry?.Complete == true;
		var failed = entry?.Failed == true;

		HashSet<string> statuses = new(acceptedStatuses, StringComparer.OrdinalIgnoreCase);
		var wantsActive = statuses.Contains(StatusActive);

		if (complete) {
			if (statuses.Contains(StatusComplete))
				return PrerequisiteGate.Satisfied;
			// An active-only requirement may have unlocked the dependent task
			// before it completed. Without progress on the dependent task this is
			// uncertain, not proof that the dependent task is permanently dead.
			return wantsActive ? PrerequisiteGate.UnverifiableActiveState : PrerequisiteGate.MismatchedEndState;
		}
		if (failed)
			return statuses.Contains(StatusFailed) ? PrerequisiteGate.Satisfied : PrerequisiteGate.MismatchedEndState;
		// Prereq neither complete nor failed: satisfied only when the requirement
		// accepts an in-progress ("active") task AND the tracker shows progress on it.
		if (wantsActive && !statuses.Contains(StatusComplete) && !statuses.Contains(StatusFailed)) {
			if (tasksById.TryGetValue(prereqId, out var prereqTask)
				&& TaskShowsProgress(prereqTask, progress)) {
				// Prereq neither complete nor failed: satisfied only when the requirement
				// accepts an in-progress ("active") task AND the tracker shows progress on it.
				return PrerequisiteGate.Satisfied;
			} else {
				// Prereq neither complete nor failed: satisfied only when the requirement
				// accepts an in-progress ("active") task AND the tracker shows progress on it.
				return PrerequisiteGate.UnverifiableActiveState;
			}
		} else {
			// Prereq neither complete nor failed: satisfied only when the requirement
			// accepts an in-progress ("active") task AND the tracker shows progress on it.
			return PrerequisiteGate.LockedByKnownGate;
		}
	}

	/// <summary>
	/// The tracker only records completed/failed tasks; started-but-unfinished tasks
	/// are observable through objective progress entries.
	/// </summary>
	internal static bool TaskShowsProgress(TarkovTask task, UserProgress progress) {
		var taskEntry = progress.Tasks.FirstOrDefault(p => p.Id == task.Id);
		return taskEntry is not { Complete: true } and not { Failed: true } and not { Invalid: true } && task.Objectives is { Count: > 0 }
			&& task.Objectives.Any(o =>
				!string.IsNullOrEmpty(o.Id) && progress.TaskObjectives.Any(p => p.Id == o.Id && !p.Invalid)
			);
	}
}

/// <summary>
/// Tasks gated by a story-chain counter, grouped by the counter they measure.
///
/// Built once per catalogue so a chain gate can be settled while a search list
/// paints, rather than rescanning every task for every row that renders one.
/// </summary>
internal sealed class QuestChainIndex {
	private readonly Dictionary<string, List<(int Value, TarkovTask Task)>> _chains = new(StringComparer.Ordinal);

	/// <summary>Indexes every chain-gated task in the catalogue.</summary>
	public static QuestChainIndex Build(IEnumerable<TarkovTask> tasks) {
		var index = new QuestChainIndex();

		foreach (var task in tasks) {
			foreach (var requirement in task.OtherRequirements) {
				if (requirement.VariableId is not { Length: > 0 }) continue;
				if (!QuestNeedClassifier.IsChainCounter(requirement)) continue;

				if (!index._chains.TryGetValue(requirement.VariableId, out var stages)) {
					index._chains[requirement.VariableId] = stages = [];
				}

				stages.Add((requirement.Value, task));
			}
		}

		return index;
	}

	/// <summary>
	/// Whether a chain counter gate can be shown to hold.
	///
	/// Reaching stage M of a chain proves the counter is at least M, and a story
	/// counter only advances, so a gate asking for M or less is settled. Nothing
	/// in the data bounds the counter from above, so a gate asking for more stays
	/// unknown rather than being guessed as locked.
	/// </summary>
	public bool Met(TaskOtherRequirement requirement, UserProgress progress) {
		if (!QuestNeedClassifier.IsChainCounter(requirement)) return false;
		if (!string.Equals(requirement.CompareMethod, ">=", StringComparison.Ordinal)) return false;

		return ReachedStage(requirement.VariableId, progress) is int reached && reached >= requirement.Value;
	}

	/// <summary>
	/// Highest chain stage the player has demonstrably reached, or null when no
	/// task in the chain shows any progress. A task that is complete or under way
	/// is itself proof its own gate was crossed.
	/// </summary>
	private int? ReachedStage(string? variableId, UserProgress progress) {
		if (variableId is not { Length: > 0 } || !_chains.TryGetValue(variableId, out var stages)) return null;

		int? reached = null;
		foreach (var (value, task) in stages) {
			if (!Item.IsTaskComplete(task, progress) && !QuestNeedClassifier.TaskShowsProgress(task, progress)) continue;
			if (reached is null || value > reached) reached = value;
		}

		return reached;
	}
}
