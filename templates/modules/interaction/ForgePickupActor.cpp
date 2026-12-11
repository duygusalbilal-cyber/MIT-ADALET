// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgePickupActor.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/GameInstance.h"
#include "GameFramework/PlayerController.h"
#include "GameFramework/Pawn.h"
#include "UObject/ConstructorHelpers.h"
#include "{{PROJECT}}HUD.h"
// @forge-if inventory
#include "ForgeInventoryComponent.h"
// @forge-endif
// @forge-if quest
#include "ForgeQuestSubsystem.h"
// @forge-endif
// @forge-if evidence
#include "ForgeEvidenceSubsystem.h"
// @forge-endif

AForgePickupActor::AForgePickupActor()
{
	Mesh = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Mesh"));
	SetRootComponent(Mesh);
	Mesh->SetCollisionProfileName(TEXT("BlockAllDynamic"));
	Mesh->SetRelativeScale3D(FVector(0.4f));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	if (Cube.Succeeded())
	{
		Mesh->SetStaticMesh(Cube.Object);
	}
}

FText AForgePickupActor::GetInteractionPrompt_Implementation() const
{
	return FText::Format(NSLOCTEXT("Forge", "PickupPrompt", "Al: {0}"), DisplayName);
}

void AForgePickupActor::Interact_Implementation(AActor* InstigatorActor)
{
	bool bTaken = true;
// @forge-if inventory
	if (UForgeInventoryComponent* Inventory = InstigatorActor ? InstigatorActor->FindComponentByClass<UForgeInventoryComponent>() : nullptr)
	{
		bTaken = Inventory->AddItem(ItemId, Count);
	}
// @forge-endif
// @forge-if quest
	if (bTaken && !QuestId.IsNone())
	{
		if (UForgeQuestSubsystem* Quests = GetGameInstance() ? GetGameInstance()->GetSubsystem<UForgeQuestSubsystem>() : nullptr)
		{
			Quests->AddProgress(QuestId, 1);
		}
	}
// @forge-endif
// @forge-if evidence
	if (bTaken && !EvidenceId.IsNone())
	{
		if (UForgeEvidenceSubsystem* EvidenceSys = GetGameInstance() ? GetGameInstance()->GetSubsystem<UForgeEvidenceSubsystem>() : nullptr)
		{
			EvidenceSys->AddEvidence(EvidenceId, DisplayName, Description);
		}
	}
// @forge-endif

	if (APawn* Pawn = Cast<APawn>(InstigatorActor))
	{
		if (APlayerController* PC = Cast<APlayerController>(Pawn->GetController()))
		{
			if (A{{PROJECT}}HUD* Hud = Cast<A{{PROJECT}}HUD>(PC->GetHUD()))
			{
				Hud->ShowSubtitle(FText::GetEmpty(),
					bTaken ? FText::Format(NSLOCTEXT("Forge", "PickedUp", "{0} alindi"), DisplayName)
					       : NSLOCTEXT("Forge", "InventoryFull", "Envanter dolu"), 2.f);
			}
		}
	}

	if (bTaken && bDestroyOnPickup)
	{
		Destroy();
	}
}
