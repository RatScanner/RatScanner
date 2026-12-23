using Newtonsoft.Json;
using RatScanner.FetchModels.TarkovTracker;
using RatScanner.TarkovDev.Json;
using System.Collections.Generic;
using Xunit;

namespace RatScanner.Tests;

public class QuestAcceptanceTests {
	[Theory]
	[InlineData("""{"id":"quest","active":true}""", false, true)]
	[InlineData("""{"id":"quest","active":false}""", true, false)]
	[InlineData("""{"id":"quest"}""", true, true)]
	[InlineData("""{"id":"quest"}""", false, false)]
	[InlineData("""{"id":"quest","active":true,"complete":true}""", true, false)]
	[InlineData("""{"id":"quest","active":true,"failed":true}""", true, false)]
	[InlineData("""{"id":"quest","active":true,"invalid":true}""", true, false)]
	public void AcceptanceOverridesLegacyObjectiveInference(string json, bool hasObjectiveProgress, bool expected) {
		var task = new TarkovTask { Id = "quest", Objectives = [new TaskObjective { Id = "objective" }] };
		var progress = new UserProgress {
			Tasks = [JsonConvert.DeserializeObject<Progress>(json)!],
			TaskObjectives = [new Progress { Id = "objective", Count = hasObjectiveProgress ? 1 : 0 }],
		};

		Assert.Equal(expected, QuestNeedClassifier.TaskShowsProgress(task, progress));
	}

	[Theory]
	[InlineData(null, 0, QuestAvailability.Unknown, TaskStatus.Unknown)]
	[InlineData(null, 1, QuestAvailability.Available, TaskStatus.Active)]
	[InlineData(false, 1, QuestAvailability.Locked, TaskStatus.Unknown)]
	[InlineData(true, 0, QuestAvailability.Available, TaskStatus.Active)]
	public void ActiveOnlyPrerequisite(bool? active, int count, QuestAvailability availability, TaskStatus status) {
		var prereq = new TarkovTask { Id = "pre", Objectives = [new TaskObjective { Id = "obj" }] };
		var requirement = new TaskRequirement { Task = prereq.Id, Status = ["active"] };
		var task = new TarkovTask { Id = "next", TaskRequirements = [requirement] };
		var progress = new UserProgress {
			Tasks = [new Progress { Id = prereq.Id, Active = active }],
			TaskObjectives = [new Progress { Id = "obj", Count = count }],
		};
		var tasks = TaskExtensions.BuildTaskLookup([prereq, task]);

		Assert.Equal(availability, TaskExtensions.AvailabilityFor(task, tasks, QuestChainIndex.Build(tasks.Values), progress));
		Assert.Equal(status, TaskExtensions.PrerequisiteFor(prereq, progress).Status);
	}

	[Fact]
	public void AcceptedTaskIsStillActiveUntilTurnIn() {
		var task = new TarkovTask { Id = "quest", Objectives = [new TaskObjective { Id = "objective" }] };
		var progress = new UserProgress {
			Tasks = [new Progress { Id = task.Id, Active = true }],
			TaskObjectives = [new Progress { Id = "objective", Complete = true }],
		};

		Assert.Equal(TaskStatus.Active, TaskExtensions.PrerequisiteFor(task, progress).Status);
	}

	[Fact]
	public void FailedLocalTaskDoesNotSatisfyCompletionOrProveAChainStage() {
		var task = new TarkovTask { Id = "quest" };
		var next = new TarkovTask { Id = "next", TaskRequirements = [new TaskRequirement { Task = task.Id, Status = ["complete"] }] };
		var progress = new UserProgress { Tasks = [new Progress { Id = task.Id, Complete = true, Failed = true }] };
		var tasks = TaskExtensions.BuildTaskLookup([task, next]);

		Assert.False(QuestNeedClassifier.HasReachedTask(task, progress));
		Assert.Equal(QuestAvailability.Locked, TaskExtensions.AvailabilityFor(next, tasks, QuestChainIndex.Build(tasks.Values), progress));
	}

	[Fact]
	public void EarlierObjectiveProgressStillProvesAChainStageWasReached() {
		var task = new TarkovTask { Id = "quest", Objectives = [new TaskObjective { Id = "objective" }] };
		var progress = new UserProgress {
			Tasks = [new Progress { Id = task.Id, Active = false, Failed = true }],
			TaskObjectives = [new Progress { Id = "objective", Count = 1 }],
		};

		Assert.False(QuestNeedClassifier.TaskShowsProgress(task, progress));
		Assert.True(QuestNeedClassifier.HasReachedTask(task, progress));
	}

	[Fact]
	public void AcceptedTaskStaysActiveWhenCatalogueGatesCannotBeMet() {
		var task = new TarkovTask { Id = "quest", FactionName = "BEAR" };
		var progress = new UserProgress {
			PmcFaction = "USEC",
			Tasks = [new Progress { Id = task.Id, Active = true }],
		};
		var tasks = new Dictionary<string, TarkovTask> { [task.Id] = task };
		var chains = QuestChainIndex.Build([task]);

		Assert.Equal(QuestGate.ActiveNow, QuestNeedClassifier.ClassifyGate(task, tasks, chains, progress, out _));
		Assert.Equal(QuestAvailability.InProgress, TaskExtensions.AvailabilityFor(task, tasks, chains, progress));
	}
}
