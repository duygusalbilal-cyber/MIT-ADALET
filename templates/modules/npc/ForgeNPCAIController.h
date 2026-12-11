// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "AIController.h"
#include "ForgeNPCAIController.generated.h"

/** Basit davranış: NavMesh üzerinde belirli aralıklarla rastgele bir noktaya yürür. */
UCLASS()
class {{API}} AForgeNPCAIController : public AAIController
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|AI")
	float WanderRadius = 1200.f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|AI", meta = (ClampMin = "0.5"))
	float WanderInterval = 4.f;

	UFUNCTION(BlueprintCallable, Category = "Forge|AI")
	void SetWanderingEnabled(bool bEnabled);

protected:
	virtual void OnPossess(APawn* InPawn) override;
	virtual void OnUnPossess() override;

private:
	void Wander();

	FTimerHandle WanderTimer;
	FVector HomeLocation = FVector::ZeroVector;
	bool bWanderEnabled = true;
};
