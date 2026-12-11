// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "{{PROJECT}}GameInstance.h"
#include "{{PROJECT}}SaveGame.h"
#include "{{PROJECT}}Character.h"
#include "{{PROJECT}}HUD.h"
#include "Kismet/GameplayStatics.h"
#include "GameFramework/PlayerController.h"
// @forge-if inventory
#include "ForgeInventoryComponent.h"
// @forge-endif
// @forge-if quest
#include "ForgeQuestSubsystem.h"
// @forge-endif
// @forge-if health
#include "ForgeHealthComponent.h"
// @forge-endif
// @forge-if evidence
#include "ForgeEvidenceSubsystem.h"
// @forge-endif
// @forge-if phone
#include "ForgePhoneComponent.h"
// @forge-endif

namespace ForgeSave
{
	static void Notify(UGameInstance* GI, const FText& Message)
	{
		if (APlayerController* PC = GI ? GI->GetFirstLocalPlayerController() : nullptr)
		{
			if (A{{PROJECT}}HUD* Hud = Cast<A{{PROJECT}}HUD>(PC->GetHUD()))
			{
				Hud->ShowSubtitle(FText::GetEmpty(), Message, 2.f);
			}
		}
	}
}

bool U{{PROJECT}}GameInstance::HasSave(const FString& SlotName) const
{
	return UGameplayStatics::DoesSaveGameExist(SlotName, 0);
}

bool U{{PROJECT}}GameInstance::SaveProgress(const FString& SlotName)
{
	APlayerController* PC = GetFirstLocalPlayerController();
	A{{PROJECT}}Character* Player = PC ? Cast<A{{PROJECT}}Character>(PC->GetPawn()) : nullptr;
	if (!Player)
	{
		return false;
	}

	U{{PROJECT}}SaveGame* Save = Cast<U{{PROJECT}}SaveGame>(UGameplayStatics::CreateSaveGameObject(U{{PROJECT}}SaveGame::StaticClass()));
	Save->MapName = UGameplayStatics::GetCurrentLevelName(Player, true);
	Save->PlayerTransform = Player->GetActorTransform();
	Save->ControlRotation = PC->GetControlRotation();
	Save->SavedAt = FDateTime::Now();
// @forge-if inventory
	if (Player->Inventory)
	{
		Save->Items = Player->Inventory->GetItems();
	}
// @forge-endif
// @forge-if quest
	if (UForgeQuestSubsystem* Quests = GetSubsystem<UForgeQuestSubsystem>())
	{
		Save->Quests = Quests->GetAllQuests();
	}
// @forge-endif
// @forge-if health
	if (Player->Health)
	{
		Save->Health = Player->Health->GetHealth();
	}
// @forge-endif
// @forge-if evidence
	if (UForgeEvidenceSubsystem* EvidenceSys = GetSubsystem<UForgeEvidenceSubsystem>())
	{
		Save->Evidence = EvidenceSys->GetAllEvidence();
	}
// @forge-endif
// @forge-if phone
	if (Player->Phone)
	{
		Save->PhoneMessages = Player->Phone->GetMessages();
	}
// @forge-endif

	const bool bOk = UGameplayStatics::SaveGameToSlot(Save, SlotName, 0);
	ForgeSave::Notify(this, bOk ? NSLOCTEXT("Forge", "Saved", "Kaydedildi") : NSLOCTEXT("Forge", "SaveFailed", "Kayit basarisiz"));
	return bOk;
}

bool U{{PROJECT}}GameInstance::LoadProgress(const FString& SlotName)
{
	if (!HasSave(SlotName))
	{
		ForgeSave::Notify(this, NSLOCTEXT("Forge", "NoSave", "Kayit bulunamadi"));
		return false;
	}
	U{{PROJECT}}SaveGame* Save = Cast<U{{PROJECT}}SaveGame>(UGameplayStatics::LoadGameFromSlot(SlotName, 0));
	APlayerController* PC = GetFirstLocalPlayerController();
	A{{PROJECT}}Character* Player = PC ? Cast<A{{PROJECT}}Character>(PC->GetPawn()) : nullptr;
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
// @forge-if inventory
	if (Player->Inventory)
	{
		Player->Inventory->SetItems(Save->Items);
	}
// @forge-endif
// @forge-if quest
	if (UForgeQuestSubsystem* Quests = GetSubsystem<UForgeQuestSubsystem>())
	{
		Quests->RestoreQuests(Save->Quests);
	}
// @forge-endif
// @forge-if health
	if (Player->Health && Save->Health >= 0.f)
	{
		Player->Health->SetHealth(Save->Health);
	}
// @forge-endif
// @forge-if evidence
	if (UForgeEvidenceSubsystem* EvidenceSys = GetSubsystem<UForgeEvidenceSubsystem>())
	{
		EvidenceSys->RestoreEvidence(Save->Evidence);
	}
// @forge-endif
// @forge-if phone
	if (Player->Phone)
	{
		Player->Phone->SetMessages(Save->PhoneMessages);
	}
// @forge-endif
	ForgeSave::Notify(this, NSLOCTEXT("Forge", "Loaded", "Yuklendi"));
	return true;
}
