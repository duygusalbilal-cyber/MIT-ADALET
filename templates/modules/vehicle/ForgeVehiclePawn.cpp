// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi. DENEYSEL.
#include "ForgeVehiclePawn.h"
#include "ChaosVehicleMovementComponent.h"
#include "Camera/CameraComponent.h"
#include "EnhancedInputComponent.h"
#include "EnhancedInputSubsystems.h"
#include "Engine/LocalPlayer.h"
#include "GameFramework/PlayerController.h"
#include "GameFramework/SpringArmComponent.h"
#include "InputAction.h"
#include "InputMappingContext.h"
#include "InputModifiers.h"

AForgeVehiclePawn::AForgeVehiclePawn()
{
	CameraBoom = CreateDefaultSubobject<USpringArmComponent>(TEXT("CameraBoom"));
	CameraBoom->SetupAttachment(GetMesh());
	CameraBoom->TargetArmLength = 650.f;
	CameraBoom->SocketOffset = FVector(0.f, 0.f, 150.f);
	CameraBoom->bUsePawnControlRotation = false;
	CameraBoom->bEnableCameraLag = true;
	Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));
	Camera->SetupAttachment(CameraBoom, USpringArmComponent::SocketName);
}

void AForgeVehiclePawn::EnsureInputAssets()
{
	if (RuntimeContext)
	{
		return;
	}
	ThrottleAction = NewObject<UInputAction>(this, TEXT("IA_Throttle"));
	ThrottleAction->ValueType = EInputActionValueType::Axis1D;
	SteerAction = NewObject<UInputAction>(this, TEXT("IA_Steer"));
	SteerAction->ValueType = EInputActionValueType::Axis1D;
	HandbrakeAction = NewObject<UInputAction>(this, TEXT("IA_Handbrake"));
	HandbrakeAction->ValueType = EInputActionValueType::Boolean;

	RuntimeContext = NewObject<UInputMappingContext>(this, TEXT("IMC_ForgeVehicle"));
	RuntimeContext->MapKey(ThrottleAction, EKeys::W);
	RuntimeContext->MapKey(ThrottleAction, EKeys::S).Modifiers.Add(NewObject<UInputModifierNegate>(this));
	RuntimeContext->MapKey(SteerAction, EKeys::D);
	RuntimeContext->MapKey(SteerAction, EKeys::A).Modifiers.Add(NewObject<UInputModifierNegate>(this));
	RuntimeContext->MapKey(SteerAction, EKeys::Gamepad_LeftX);
	RuntimeContext->MapKey(HandbrakeAction, EKeys::SpaceBar);
}

void AForgeVehiclePawn::PawnClientRestart()
{
	Super::PawnClientRestart();
	EnsureInputAssets();
	if (APlayerController* PC = Cast<APlayerController>(GetController()))
	{
		if (UEnhancedInputLocalPlayerSubsystem* Subsystem = ULocalPlayer::GetSubsystem<UEnhancedInputLocalPlayerSubsystem>(PC->GetLocalPlayer()))
		{
			Subsystem->ClearAllMappings();
			Subsystem->AddMappingContext(RuntimeContext, 0);
		}
	}
}

void AForgeVehiclePawn::SetupPlayerInputComponent(UInputComponent* PlayerInputComponent)
{
	Super::SetupPlayerInputComponent(PlayerInputComponent);
	EnsureInputAssets();
	if (UEnhancedInputComponent* Input = Cast<UEnhancedInputComponent>(PlayerInputComponent))
	{
		Input->BindAction(ThrottleAction, ETriggerEvent::Triggered, this, &AForgeVehiclePawn::Throttle);
		Input->BindAction(ThrottleAction, ETriggerEvent::Completed, this, &AForgeVehiclePawn::Throttle);
		Input->BindAction(SteerAction, ETriggerEvent::Triggered, this, &AForgeVehiclePawn::Steer);
		Input->BindAction(SteerAction, ETriggerEvent::Completed, this, &AForgeVehiclePawn::Steer);
		Input->BindAction(HandbrakeAction, ETriggerEvent::Started, this, &AForgeVehiclePawn::HandbrakeOn);
		Input->BindAction(HandbrakeAction, ETriggerEvent::Completed, this, &AForgeVehiclePawn::HandbrakeOff);
	}
}

void AForgeVehiclePawn::Throttle(const FInputActionValue& Value)
{
	const float V = Value.Get<float>();
	GetVehicleMovementComponent()->SetThrottleInput(FMath::Max(0.f, V));
	GetVehicleMovementComponent()->SetBrakeInput(FMath::Max(0.f, -V));
}

void AForgeVehiclePawn::Steer(const FInputActionValue& Value)
{
	GetVehicleMovementComponent()->SetSteeringInput(Value.Get<float>());
}

void AForgeVehiclePawn::HandbrakeOn()
{
	GetVehicleMovementComponent()->SetHandbrakeInput(true);
}

void AForgeVehiclePawn::HandbrakeOff()
{
	GetVehicleMovementComponent()->SetHandbrakeInput(false);
}
