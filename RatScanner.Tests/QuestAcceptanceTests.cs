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
