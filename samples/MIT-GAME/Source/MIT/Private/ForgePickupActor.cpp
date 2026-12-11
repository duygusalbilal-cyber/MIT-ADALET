// Unreal Game Forge 0.1.0 tarafından üretildi.
#include "ForgePickupActor.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/GameInstance.h"
#include "GameFramework/PlayerController.h"
#include "GameFramework/Pawn.h"
#include "UObject/ConstructorHelpers.h"
#include "MITHUD.h"
#include "ForgeInventoryComponent.h"
#include "ForgeQuestSubsystem.h"
#include "ForgeEvidenceSubsystem.h"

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
	if (UForgeInventoryComponent* Inventory = InstigatorActor ? InstigatorActor->FindComponentByClass<UForgeInventoryComponent>() : nullptr)
	{
		bTaken = Inventory->AddItem(ItemId, Count);
	}
	if (bTaken && !QuestId.IsNone())
	{
		if (UForgeQuestSubsystem* Quests = GetGameInstance() ? GetGameInstance()->GetSubsystem<UForgeQuestSubsystem>() : nullptr)
		{
			Quests->AddProgress(QuestId, 1);
		}
	}
	if (bTaken && !EvidenceId.IsNone())
	{
		if (UForgeEvidenceSubsystem* EvidenceSys = GetGameInstance() ? GetGameInstance()->GetSubsystem<UForgeEvidenceSubsystem>() : nullptr)
		{
			EvidenceSys->AddEvidence(EvidenceId, DisplayName, Description);
		}
	}

	if (APawn* Pawn = Cast<APawn>(InstigatorActor))
	{
		if (APlayerController* PC = Cast<APlayerController>(Pawn->GetController()))
		{
			if (AMITHUD* Hud = Cast<AMITHUD>(PC->GetHUD()))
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
