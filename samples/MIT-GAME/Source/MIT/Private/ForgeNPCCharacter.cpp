// Unreal Game Forge 0.1.0 tarafından üretildi.
#include "ForgeNPCCharacter.h"
#include "ForgeNPCAIController.h"
#include "Components/CapsuleComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "UObject/ConstructorHelpers.h"
#include "ForgeDialogueComponent.h"

AForgeNPCCharacter::AForgeNPCCharacter()
{
	AIControllerClass = AForgeNPCAIController::StaticClass();
	AutoPossessAI = EAutoPossessAI::PlacedInWorldOrSpawned;
	GetCharacterMovement()->MaxWalkSpeed = 180.f;
	GetCharacterMovement()->bOrientRotationToMovement = true;
	bUseControllerRotationYaw = false;

	PlaceholderBody = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("PlaceholderBody"));
	PlaceholderBody->SetupAttachment(RootComponent);
	PlaceholderBody->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	PlaceholderBody->SetRelativeScale3D(FVector(0.8f, 0.8f, 1.9f));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cylinder(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	if (Cylinder.Succeeded())
	{
		PlaceholderBody->SetStaticMesh(Cylinder.Object);
	}
	// Etkileşim iz düşümü kapsülü görebilsin
	GetCapsuleComponent()->SetCollisionResponseToChannel(ECC_Visibility, ECR_Block);

	Dialogue = CreateDefaultSubobject<UForgeDialogueComponent>(TEXT("Dialogue"));
	FForgeDialogueLine Hello;
	Hello.Speaker = DisplayName;
	Hello.Line = NSLOCTEXT("Forge", "NpcHello", "Merhaba! Bu replik ForgeDialogue bileseninden geliyor.");
	Hello.Duration = 3.5f;
	Dialogue->InlineLines.Add(Hello);
}

FText AForgeNPCCharacter::GetInteractionPrompt_Implementation() const
{
	return FText::Format(NSLOCTEXT("Forge", "TalkPrompt", "Konus: {0}"), DisplayName);
}

void AForgeNPCCharacter::Interact_Implementation(AActor* InstigatorActor)
{
	if (Dialogue)
	{
		if (AForgeNPCAIController* AI = Cast<AForgeNPCAIController>(GetController()))
		{
			AI->SetWanderingEnabled(false);
		}
		if (InstigatorActor)
		{
			const FVector ToPlayer = InstigatorActor->GetActorLocation() - GetActorLocation();
			SetActorRotation(FRotator(0.f, ToPlayer.Rotation().Yaw, 0.f));
		}
		Dialogue->StartDialogue();
	}
}

void AForgeNPCCharacter::BeginPlay()
{
	Super::BeginPlay();
	if (Dialogue)
	{
		Dialogue->OnDialogueEnded.AddDynamic(this, &AForgeNPCCharacter::HandleDialogueEnded);
	}
}

void AForgeNPCCharacter::HandleDialogueEnded()
{
	if (AForgeNPCAIController* AI = Cast<AForgeNPCAIController>(GetController()))
	{
		AI->SetWanderingEnabled(true);
	}
}
