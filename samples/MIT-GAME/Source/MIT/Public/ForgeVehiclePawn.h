// Unreal Game Forge 0.1.0 tarafından üretildi. DENEYSEL: araç modeli kullanıcı tarafından sağlanmalıdır.
#pragma once

#include "CoreMinimal.h"
#include "WheeledVehiclePawn.h"
#include "InputActionValue.h"
#include "ForgeVehiclePawn.generated.h"

class USpringArmComponent;
class UCameraComponent;
class UInputAction;
class UInputMappingContext;

UCLASS()
class MIT_API AForgeVehiclePawn : public AWheeledVehiclePawn
{
	GENERATED_BODY()

public:
	AForgeVehiclePawn();

	virtual void SetupPlayerInputComponent(UInputComponent* PlayerInputComponent) override;
	virtual void PawnClientRestart() override;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|Vehicle")
	TObjectPtr<USpringArmComponent> CameraBoom;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|Vehicle")
	TObjectPtr<UCameraComponent> Camera;

protected:
	void Throttle(const FInputActionValue& Value);
	void Steer(const FInputActionValue& Value);
	void HandbrakeOn();
	void HandbrakeOff();

private:
	void EnsureInputAssets();

	UPROPERTY(Transient)
	TObjectPtr<UInputMappingContext> RuntimeContext;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> ThrottleAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> SteerAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> HandbrakeAction;
};
