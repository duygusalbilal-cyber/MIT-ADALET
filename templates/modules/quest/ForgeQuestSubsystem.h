// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "ForgeQuestSubsystem.generated.h"

UENUM(BlueprintType)
enum class EForgeQuestState : uint8
{
	NotStarted,
	Active,
	Completed,
	Failed
};

USTRUCT(BlueprintType)
struct FForgeQuestRecord
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Quest")
	FName QuestId;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Quest")
	EForgeQuestState State = EForgeQuestState::NotStarted;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Quest")
	int32 Progress = 0;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Quest")
	int32 Goal = 1;
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE_TwoParams(FForgeQuestChangedSignature, FName, QuestId, EForgeQuestState, NewState);

UCLASS()
class {{API}} UForgeQuestSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()

public:
	/** Görevi başlatır. Zaten aktif veya tamamlanmışsa false döner. */
	UFUNCTION(BlueprintCallable, Category = "Forge|Quest")
	bool StartQuest(FName QuestId, int32 Goal = 1);

	/** İlerleme ekler; hedefe ulaşınca görev tamamlanır. */
	UFUNCTION(BlueprintCallable, Category = "Forge|Quest")
	void AddProgress(FName QuestId, int32 Amount = 1);

	UFUNCTION(BlueprintCallable, Category = "Forge|Quest")
	void CompleteQuest(FName QuestId);

	UFUNCTION(BlueprintCallable, Category = "Forge|Quest")
	void FailQuest(FName QuestId);

	UFUNCTION(BlueprintPure, Category = "Forge|Quest")
	EForgeQuestState GetQuestState(FName QuestId) const;

	UFUNCTION(BlueprintPure, Category = "Forge|Quest")
	TArray<FForgeQuestRecord> GetAllQuests() const;

	UFUNCTION(BlueprintCallable, Category = "Forge|Quest")
	void RestoreQuests(const TArray<FForgeQuestRecord>& Records);

	UPROPERTY(BlueprintAssignable, Category = "Forge|Quest")
	FForgeQuestChangedSignature OnQuestChanged;

private:
	void SetState(FForgeQuestRecord& Record, EForgeQuestState NewState);

	UPROPERTY()
	TMap<FName, FForgeQuestRecord> Quests;
};
