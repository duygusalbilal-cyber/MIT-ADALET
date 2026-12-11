// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeQuestSubsystem.h"

void UForgeQuestSubsystem::SetState(FForgeQuestRecord& Record, EForgeQuestState NewState)
{
	if (Record.State != NewState)
	{
		Record.State = NewState;
		OnQuestChanged.Broadcast(Record.QuestId, NewState);
	}
}

bool UForgeQuestSubsystem::StartQuest(FName QuestId, int32 Goal)
{
	if (QuestId.IsNone())
	{
		return false;
	}
	FForgeQuestRecord& Record = Quests.FindOrAdd(QuestId);
	if (Record.State == EForgeQuestState::Active || Record.State == EForgeQuestState::Completed)
	{
		return false;
	}
	Record.QuestId = QuestId;
	Record.Goal = FMath::Max(1, Goal);
	Record.Progress = 0;
	SetState(Record, EForgeQuestState::Active);
	return true;
}

void UForgeQuestSubsystem::AddProgress(FName QuestId, int32 Amount)
{
	FForgeQuestRecord* Record = Quests.Find(QuestId);
	if (!Record || Record->State != EForgeQuestState::Active)
	{
		return;
	}
	Record->Progress = FMath::Clamp(Record->Progress + Amount, 0, Record->Goal);
	if (Record->Progress >= Record->Goal)
	{
		SetState(*Record, EForgeQuestState::Completed);
	}
}

void UForgeQuestSubsystem::CompleteQuest(FName QuestId)
{
	if (FForgeQuestRecord* Record = Quests.Find(QuestId))
	{
		Record->Progress = Record->Goal;
		SetState(*Record, EForgeQuestState::Completed);
	}
}

void UForgeQuestSubsystem::FailQuest(FName QuestId)
{
	if (FForgeQuestRecord* Record = Quests.Find(QuestId))
	{
		SetState(*Record, EForgeQuestState::Failed);
	}
}

EForgeQuestState UForgeQuestSubsystem::GetQuestState(FName QuestId) const
{
	const FForgeQuestRecord* Record = Quests.Find(QuestId);
	return Record ? Record->State : EForgeQuestState::NotStarted;
}

TArray<FForgeQuestRecord> UForgeQuestSubsystem::GetAllQuests() const
{
	TArray<FForgeQuestRecord> Result;
	Quests.GenerateValueArray(Result);
	return Result;
}

void UForgeQuestSubsystem::RestoreQuests(const TArray<FForgeQuestRecord>& Records)
{
	Quests.Reset();
	for (const FForgeQuestRecord& R : Records)
	{
		if (!R.QuestId.IsNone())
		{
			Quests.Add(R.QuestId, R);
			OnQuestChanged.Broadcast(R.QuestId, R.State);
		}
	}
}
