// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/SaveGame.h"
// @forge-if inventory
#include "ForgeInventoryComponent.h"
// @forge-endif
// @forge-if quest
#include "ForgeQuestSubsystem.h"
// @forge-endif
// @forge-if evidence
#include "ForgeEvidenceSubsystem.h"
// @forge-endif
// @forge-if phone
#include "ForgePhoneComponent.h"
// @forge-endif
#include "{{PROJECT}}SaveGame.generated.h"

UCLASS()
class {{API}} U{{PROJECT}}SaveGame : public USaveGame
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

// @forge-if inventory
	UPROPERTY(SaveGame)
	TArray<FForgeItemStack> Items;
// @forge-endif
// @forge-if quest
	UPROPERTY(SaveGame)
	TArray<FForgeQuestRecord> Quests;
// @forge-endif
// @forge-if health
	UPROPERTY(SaveGame)
	float Health = -1.f;
// @forge-endif
// @forge-if evidence
	UPROPERTY(SaveGame)
	TArray<FForgeEvidence> Evidence;
// @forge-endif
// @forge-if phone
	UPROPERTY(SaveGame)
	TArray<FForgePhoneMessage> PhoneMessages;
// @forge-endif
};
