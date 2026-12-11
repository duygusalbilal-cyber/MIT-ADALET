// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "{{PROJECT}}Character.h"
#include "{{PROJECT}}GameInstance.h"
#include "Camera/CameraComponent.h"
#include "Components/CapsuleComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "EnhancedInputComponent.h"
#include "EnhancedInputSubsystems.h"
#include "Engine/LocalPlayer.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/PlayerController.h"
#include "GameFramework/SpringArmComponent.h"
#include "InputAction.h"
#include "InputMappingContext.h"
#include "InputModifiers.h"
#include "UObject/ConstructorHelpers.h"
// @forge-if interaction
#include "ForgeInteractionComponent.h"
// @forge-endif
// @forge-if inventory
#include "ForgeInventoryComponent.h"
// @forge-endif
// @forge-if health
#include "ForgeHealthComponent.h"
// @forge-endif
// @forge-if phone
#include "ForgePhoneComponent.h"
// @forge-endif

A{{PROJECT}}Character::A{{PROJECT}}Character()
{
	GetCapsuleComponent()->InitCapsuleSize(42.f, 96.f);

	UCharacterMovementComponent* MoveComp = GetCharacterMovement();
	MoveComp->JumpZVelocity = 600.f;
	MoveComp->AirControl = 0.35f;
	MoveComp->MaxWalkSpeed = 500.f;
	MoveComp->BrakingDecelerationWalking = 2000.f;

	CameraBoom = CreateDefaultSubobject<USpringArmComponent>(TEXT("CameraBoom"));
	CameraBoom->SetupAttachment(RootComponent);
	Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));

	if (bFirstPerson)
	{
		// Birinci şahıs: kamera göz hizasında, karakter kontrol yönüne döner.
		CameraBoom->TargetArmLength = 0.f;
		CameraBoom->SetRelativeLocation(FVector(10.f, 0.f, 64.f));
		CameraBoom->bUsePawnControlRotation = true;
		CameraBoom->bDoCollisionTest = false;
		Camera->SetupAttachment(CameraBoom, USpringArmComponent::SocketName);
		Camera->bUsePawnControlRotation = false;
		bUseControllerRotationYaw = true;
		MoveComp->bOrientRotationToMovement = false;
	}
	else
	{
		// Üçüncü şahıs: kamera kolu, karakter hareket yönüne döner.
		CameraBoom->TargetArmLength = 400.f;
		CameraBoom->SocketOffset = FVector(0.f, 40.f, 60.f);
		CameraBoom->bUsePawnControlRotation = true;
		Camera->SetupAttachment(CameraBoom, USpringArmComponent::SocketName);
		Camera->bUsePawnControlRotation = false;
		bUseControllerRotationYaw = false;
		bUseControllerRotationPitch = false;
		bUseControllerRotationRoll = false;
		MoveComp->bOrientRotationToMovement = true;
		MoveComp->RotationRate = FRotator(0.f, 540.f, 0.f);
	}

	PlaceholderBody = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("PlaceholderBody"));
	PlaceholderBody->SetupAttachment(RootComponent);
	PlaceholderBody->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	PlaceholderBody->SetRelativeScale3D(FVector(0.8f, 0.8f, 1.9f));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cylinder(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	if (Cylinder.Succeeded())
	{
		PlaceholderBody->SetStaticMesh(Cylinder.Object);
	}
	PlaceholderBody->SetOwnerNoSee(bFirstPerson);

// @forge-if interaction
	Interaction = CreateDefaultSubobject<UForgeInteractionComponent>(TEXT("Interaction"));
// @forge-endif
// @forge-if inventory
	Inventory = CreateDefaultSubobject<UForgeInventoryComponent>(TEXT("Inventory"));
// @forge-endif
// @forge-if health
	Health = CreateDefaultSubobject<UForgeHealthComponent>(TEXT("Health"));
// @forge-endif
// @forge-if phone
	Phone = CreateDefaultSubobject<UForgePhoneComponent>(TEXT("Phone"));
// @forge-endif
// @forge-if multiplayer
	bReplicates = true;
	SetReplicateMovement(true);
// @forge-endif
}

void A{{PROJECT}}Character::EnsureInputAssets()
{
	if (RuntimeContext)
	{
		return;
	}

	auto MakeAction = [this](const TCHAR* Name, EInputActionValueType Type)
	{
		UInputAction* Action = NewObject<UInputAction>(this, Name);
		Action->ValueType = Type;
		return Action;
	};

	MoveAction = MakeAction(TEXT("IA_Move"), EInputActionValueType::Axis2D);
	LookAction = MakeAction(TEXT("IA_Look"), EInputActionValueType::Axis2D);
	JumpAction = MakeAction(TEXT("IA_Jump"), EInputActionValueType::Boolean);
	InteractAction = MakeAction(TEXT("IA_Interact"), EInputActionValueType::Boolean);
	QuickSaveAction = MakeAction(TEXT("IA_QuickSave"), EInputActionValueType::Boolean);
	QuickLoadAction = MakeAction(TEXT("IA_QuickLoad"), EInputActionValueType::Boolean);
	PhoneAction = MakeAction(TEXT("IA_Phone"), EInputActionValueType::Boolean);

	RuntimeContext = NewObject<UInputMappingContext>(this, TEXT("IMC_ForgeDefault"));

	// WASD → 2B hareket vektörü (X: sağ/sol, Y: ileri/geri)
	{
		FEnhancedActionKeyMapping& W = RuntimeContext->MapKey(MoveAction, EKeys::W);
		W.Modifiers.Add(NewObject<UInputModifierSwizzleAxis>(this));
		FEnhancedActionKeyMapping& S = RuntimeContext->MapKey(MoveAction, EKeys::S);
		S.Modifiers.Add(NewObject<UInputModifierSwizzleAxis>(this));
		S.Modifiers.Add(NewObject<UInputModifierNegate>(this));
		FEnhancedActionKeyMapping& A = RuntimeContext->MapKey(MoveAction, EKeys::A);
		A.Modifiers.Add(NewObject<UInputModifierNegate>(this));
		RuntimeContext->MapKey(MoveAction, EKeys::D);
		RuntimeContext->MapKey(MoveAction, EKeys::Gamepad_Left2D);
	}
	RuntimeContext->MapKey(LookAction, EKeys::Mouse2D);
	RuntimeContext->MapKey(LookAction, EKeys::Gamepad_Right2D);
	RuntimeContext->MapKey(JumpAction, EKeys::SpaceBar);
	RuntimeContext->MapKey(JumpAction, EKeys::Gamepad_FaceButton_Bottom);
	RuntimeContext->MapKey(InteractAction, EKeys::E);
	RuntimeContext->MapKey(InteractAction, EKeys::Gamepad_FaceButton_Left);
	RuntimeContext->MapKey(QuickSaveAction, EKeys::F5);
	RuntimeContext->MapKey(QuickLoadAction, EKeys::F9);
	RuntimeContext->MapKey(PhoneAction, EKeys::T);
	RuntimeContext->MapKey(PhoneAction, EKeys::Gamepad_Special_Left);
}

void A{{PROJECT}}Character::PawnClientRestart()
{
	Super::PawnClientRestart();
	EnsureInputAssets();

	if (APlayerController* PC = Cast<APlayerController>(GetController()))
	{
		if (UEnhancedInputLocalPlayerSubsystem* Subsystem = ULocalPlayer::GetSubsystem<UEnhancedInputLocalPlayerSubsystem>(PC->GetLocalPlayer()))
		{
			Subsystem->ClearAllMappings();
			Subsystem->AddMappingContext(DefaultMappingContext ? DefaultMappingContext.Get() : RuntimeContext.Get(), 0);
		}
	}
}

void A{{PROJECT}}Character::SetupPlayerInputComponent(UInputComponent* PlayerInputComponent)
{
	Super::SetupPlayerInputComponent(PlayerInputComponent);
	EnsureInputAssets();

	UEnhancedInputComponent* Input = Cast<UEnhancedInputComponent>(PlayerInputComponent);
	if (!Input)
	{
		UE_LOG(LogTemp, Error, TEXT("[Forge] Enhanced Input bileseni bulunamadi. Config/DefaultInput.ini ayarlarini kontrol edin."));
		return;
	}

	Input->BindAction(MoveAction, ETriggerEvent::Triggered, this, &A{{PROJECT}}Character::Move);
	Input->BindAction(LookAction, ETriggerEvent::Triggered, this, &A{{PROJECT}}Character::Look);
	Input->BindAction(JumpAction, ETriggerEvent::Started, this, &ACharacter::Jump);
	Input->BindAction(JumpAction, ETriggerEvent::Completed, this, &ACharacter::StopJumping);
	Input->BindAction(InteractAction, ETriggerEvent::Started, this, &A{{PROJECT}}Character::Interact);
	Input->BindAction(QuickSaveAction, ETriggerEvent::Started, this, &A{{PROJECT}}Character::QuickSave);
	Input->BindAction(QuickLoadAction, ETriggerEvent::Started, this, &A{{PROJECT}}Character::QuickLoad);
	Input->BindAction(PhoneAction, ETriggerEvent::Started, this, &A{{PROJECT}}Character::TogglePhone);
}

void A{{PROJECT}}Character::Move(const FInputActionValue& Value)
{
	const FVector2D Axis = Value.Get<FVector2D>();
	if (!Controller)
	{
		return;
	}
	const FRotator YawRotation(0.f, Controller->GetControlRotation().Yaw, 0.f);
	const FVector Forward = FRotationMatrix(YawRotation).GetUnitAxis(EAxis::X);
	const FVector Right = FRotationMatrix(YawRotation).GetUnitAxis(EAxis::Y);
	AddMovementInput(Forward, Axis.Y);
	AddMovementInput(Right, Axis.X);
}

void A{{PROJECT}}Character::Look(const FInputActionValue& Value)
{
	const FVector2D Axis = Value.Get<FVector2D>();
	AddControllerYawInput(Axis.X);
	AddControllerPitchInput(-Axis.Y);
}

void A{{PROJECT}}Character::Interact()
{
// @forge-if interaction
	if (Interaction)
	{
		Interaction->Interact();
	}
// @forge-endif
}

void A{{PROJECT}}Character::TogglePhone()
{
// @forge-if phone
	if (Phone)
	{
		Phone->TogglePhone();
	}
// @forge-endif
}

void A{{PROJECT}}Character::QuickSave()
{
	if (U{{PROJECT}}GameInstance* GI = GetGameInstance<U{{PROJECT}}GameInstance>())
	{
		GI->SaveProgress(TEXT("QuickSave"));
	}
}

void A{{PROJECT}}Character::QuickLoad()
{
	if (U{{PROJECT}}GameInstance* GI = GetGameInstance<U{{PROJECT}}GameInstance>())
	{
		GI->LoadProgress(TEXT("QuickSave"));
	}
}
