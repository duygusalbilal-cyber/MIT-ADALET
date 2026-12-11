// Unreal Game Forge 0.1.0 tarafından üretildi.
#include "MITGameInstance.h"
#include "MITSaveGame.h"
#include "MITCharacter.h"
#include "MITHUD.h"
#include "Kismet/GameplayStatics.h"
#include "GameFramework/PlayerController.h"
#include "ForgeInventoryComponent.h"
#include "ForgeQuestSubsystem.h"
#include "ForgeEvidenceSubsystem.h"
#include "ForgePhoneComponent.h"

namespace ForgeSave
{
	static void Notify(UGameInstance* GI, const FText& Message)
	{
		if (APlayerController* PC = GI ? GI->GetFirstLocalPlayerController() : nullptr)
		{
			if (AMITHUD* Hud = Cast<AMITHUD>(PC->GetHUD()))
			{
				Hud->ShowSubtitle(FText::GetEmpty(), Message, 2.f);
			}
		}
	}
}

bool UMITGameInstance::HasSave(const FString& SlotName) const
{
	return UGameplayStatics::DoesSaveGameExist(SlotName, 0);
}

bool UMITGameInstance::SaveProgress(const FString& SlotName)
{
	APlayerController* PC = GetFirstLocalPlayerController();
	AMITCharacter* Player = PC ? Cast<AMITCharacter>(PC->GetPawn()) : nullptr;
	if (!Player)
	{
		return false;
	}

	UMITSaveGame* Save = Cast<UMITSaveGame>(UGameplayStatics::CreateSaveGameObject(UMITSaveGame::StaticClass()));
	Save->MapName = UGameplayStatics::GetCurrentLevelName(Player, true);
	Save->PlayerTransform = Player->GetActorTransform();
	Save->ControlRotation = PC->GetControlRotation();
	Save->SavedAt = FDateTime::Now();
	if (Player->Inventory)
	{
		Save->Items = Player->Inventory->GetItems();
	}
	if (UForgeQuestSubsystem* Quests = GetSubsystem<UForgeQuestSubsystem>())
	{
		Save->Quests = Quests->GetAllQuests();
	}
	if (UForgeEvidenceSubsystem* EvidenceSys = GetSubsystem<UForgeEvidenceSubsystem>())
	{
		Save->Evidence = EvidenceSys->GetAllEvidence();
	}
	if (Player->Phone)
	{
		Save->PhoneMessages = Player->Phone->GetMessages();
	}

	const bool bOk = UGameplayStatics::SaveGameToSlot(Save, SlotName, 0);
	ForgeSave::Notify(this, bOk ? NSLOCTEXT("Forge", "Saved", "Kaydedildi") : NSLOCTEXT("Forge", "SaveFailed", "Kayit basarisiz"));
	return bOk;
}

bool UMITGameInstance::LoadProgress(const FString& SlotName)
{
	if (!HasSave(SlotName))
	{
		ForgeSave::Notify(this, NSLOCTEXT("Forge", "NoSave", "Kayit bulunamadi"));
		return false;
	}
	UMITSaveGame* Save = Cast<UMITSaveGame>(UGameplayStatics::LoadGameFromSlot(SlotName, 0));
	APlayerController* PC = GetFirstLocalPlayerController();
	AMITCharacter* Player = PC ? Cast<AMITCharacter>(PC->GetPawn()) : nullptr;
	if (!Save || !Player)
	{
		return false;
	}

	const FString CurrentMap = UGameplayStatics::GetCurrentLevelName(Player, true);
	if (!Save->MapName.IsEmpty() && Save->MapName != CurrentMap)
	{
		UE_LOG(LogTemp, Warning, TEXT("[Forge] Kayit '%s' haritasina ait, simdiki harita '%s'. Konum uygulanmadi."), *Save->MapName, *CurrentMap);
	}
	else
	{
		Player->SetActorTransform(Save->PlayerTransform, false, nullptr, ETeleportType::TeleportPhysics);
		PC->SetControlRotation(Save->ControlRotation);
	}
	if (Player->Inventory)
	{
		Player->Inventory->SetItems(Save->Items);
	}
	if (UForgeQuestSubsystem* Quests = GetSubsystem<UForgeQuestSubsystem>())
	{
		Quests->RestoreQuests(Save->Quests);
	}
	if (UForgeEvidenceSubsystem* EvidenceSys = GetSubsystem<UForgeEvidenceSubsystem>())
	{
		EvidenceSys->RestoreEvidence(Save->Evidence);
	}
	if (Player->Phone)
	{
		Player->Phone->SetMessages(Save->PhoneMessages);
	}
	ForgeSave::Notify(this, NSLOCTEXT("Forge", "Loaded", "Yuklendi"));
	return true;
}
