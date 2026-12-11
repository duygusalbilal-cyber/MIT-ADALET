// Unreal Game Forge 0.1.0 tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/SaveGame.h"
#include "ForgeInventoryComponent.h"
#include "ForgeQuestSubsystem.h"
#include "ForgeEvidenceSubsystem.h"
#include "ForgePhoneComponent.h"
#include "MITSaveGame.generated.h"

UCLASS()
class MIT_API UMITSaveGame : public USaveGame
{
	GENERATED_BODY()

public:
	UPROPERTY(SaveGame)
	int32 SaveVersion = 1;

	UPROPERTY(SaveGame)
	FString MapName;

	UPROPERTY(SaveGame)
	FTransform PlayerTransform;

	UPROPERTY(SaveGame)
	FRotator ControlRotation = FRotator::ZeroRotator;

	UPROPERTY(SaveGame)
	FDateTime SavedAt;

	UPROPERTY(SaveGame)
	TArray<FForgeItemStack> Items;
	UPROPERTY(SaveGame)
	TArray<FForgeQuestRecord> Quests;
	UPROPERTY(SaveGame)
	TArray<FForgeEvidence> Evidence;
	UPROPERTY(SaveGame)
	TArray<FForgePhoneMessage> PhoneMessages;
};
