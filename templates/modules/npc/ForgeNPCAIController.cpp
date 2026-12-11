// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeNPCAIController.h"
#include "NavigationSystem.h"
#include "Engine/World.h"
#include "GameFramework/Pawn.h"
#include "TimerManager.h"

void AForgeNPCAIController::OnPossess(APawn* InPawn)
{
	Super::OnPossess(InPawn);
	HomeLocation = InPawn ? InPawn->GetActorLocation() : FVector::ZeroVector;
	GetWorldTimerManager().SetTimer(WanderTimer, this, &AForgeNPCAIController::Wander, WanderInterval, true, FMath::FRandRange(0.5f, WanderInterval));
}

void AForgeNPCAIController::OnUnPossess()
{
	GetWorldTimerManager().ClearTimer(WanderTimer);
	Super::OnUnPossess();
}

void AForgeNPCAIController::SetWanderingEnabled(bool bEnabled)
{
	bWanderEnabled = bEnabled;
	if (!bEnabled)
	{
		StopMovement();
	}
}

void AForgeNPCAIController::Wander()
{
	APawn* ControlledPawn = GetPawn();
	if (!bWanderEnabled || !ControlledPawn)
	{
		return;
	}
	UNavigationSystemV1* Nav = UNavigationSystemV1::GetCurrent<UNavigationSystemV1>(GetWorld());
	FNavLocation Target;
	if (Nav && Nav->GetRandomReachablePointInRadius(HomeLocation, WanderRadius, Target))
	{
		MoveToLocation(Target.Location, 50.f);
	}
}
