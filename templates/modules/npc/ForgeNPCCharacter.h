// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
// @forge-if interaction
#include "ForgeInteractable.h"
// @forge-endif
#include "ForgeNPCCharacter.generated.h"

class UStaticMeshComponent;
// @forge-if dialogue
class UForgeDialogueComponent;
// @forge-endif

// @forge-if interaction
UCLASS()
class {{API}} AForgeNPCCharacter : public ACharacter, public IForgeInteractable
// @forge-else
UCLASS()
class {{API}} AForgeNPCCharacter : public ACharacter
// @forge-endif
{
	GENERATED_BODY()

public:
	AForgeNPCCharacter();

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|NPC")
	TObjectPtr<UStaticMeshComponent> PlaceholderBody;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|NPC")
	FText DisplayName = NSLOCTEXT("Forge", "NpcName", "Vatandas");

// @forge-if dialogue
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|NPC")
	TObjectPtr<UForgeDialogueComponent> Dialogue;
// @forge-endif

// @forge-if interaction
	virtual void Interact_Implementation(AActor* InstigatorActor) override;
	virtual FText GetInteractionPrompt_Implementation() const override;
// @forge-endif

// @forge-if dialogue
protected:
	virtual void BeginPlay() override;

	UFUNCTION()
	void HandleDialogueEnded();
// @forge-endif
};
