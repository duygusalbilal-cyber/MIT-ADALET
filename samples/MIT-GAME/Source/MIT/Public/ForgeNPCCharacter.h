// Unreal Game Forge 0.1.0 tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "ForgeInteractable.h"
#include "ForgeNPCCharacter.generated.h"

class UStaticMeshComponent;
class UForgeDialogueComponent;

UCLASS()
class MIT_API AForgeNPCCharacter : public ACharacter, public IForgeInteractable
{
	GENERATED_BODY()

public:
	AForgeNPCCharacter();

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|NPC")
	TObjectPtr<UStaticMeshComponent> PlaceholderBody;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|NPC")
	FText DisplayName = NSLOCTEXT("Forge", "NpcName", "Vatandas");

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|NPC")
	TObjectPtr<UForgeDialogueComponent> Dialogue;

	virtual void Interact_Implementation(AActor* InstigatorActor) override;
	virtual FText GetInteractionPrompt_Implementation() const override;

protected:
	virtual void BeginPlay() override;

	UFUNCTION()
	void HandleDialogueEnded();
};
