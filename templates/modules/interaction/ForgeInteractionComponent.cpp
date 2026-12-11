// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeInteractionComponent.h"
#include "ForgeInteractable.h"
#include "CollisionQueryParams.h"
#include "Engine/World.h"
#include "GameFramework/Controller.h"
#include "GameFramework/Pawn.h"

UForgeInteractionComponent::UForgeInteractionComponent()
{
	PrimaryComponentTick.bCanEverTick = true;
	PrimaryComponentTick.TickInterval = 0.05f;
}

void UForgeInteractionComponent::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
	Super::TickComponent(DeltaTime, TickType, ThisTickFunction);

	FocusedActor.Reset();
	APawn* Pawn = Cast<APawn>(GetOwner());
	if (!Pawn || !Pawn->IsLocallyControlled() || !Pawn->GetController())
	{
		return;
	}

	FVector ViewLocation;
	FRotator ViewRotation;
	Pawn->GetController()->GetPlayerViewPoint(ViewLocation, ViewRotation);
	const float Reach = InteractionRange + FVector::Distance(ViewLocation, Pawn->GetActorLocation());
	const FVector End = ViewLocation + ViewRotation.Vector() * Reach;

	FCollisionQueryParams Params(SCENE_QUERY_STAT(ForgeInteraction), false, Pawn);
	FHitResult Hit;
	if (GetWorld()->LineTraceSingleByChannel(Hit, ViewLocation, End, ECC_Visibility, Params))
	{
		AActor* HitActor = Hit.GetActor();
		if (HitActor && HitActor->GetClass()->ImplementsInterface(UForgeInteractable::StaticClass()))
		{
			FocusedActor = HitActor;
		}
	}
}

FText UForgeInteractionComponent::GetFocusedPrompt() const
{
	AActor* Target = FocusedActor.Get();
	return Target ? IForgeInteractable::Execute_GetInteractionPrompt(Target) : FText::GetEmpty();
}

void UForgeInteractionComponent::Interact()
{
	if (AActor* Target = FocusedActor.Get())
	{
		IForgeInteractable::Execute_Interact(Target, GetOwner());
		OnInteracted.Broadcast(Target);
	}
}
