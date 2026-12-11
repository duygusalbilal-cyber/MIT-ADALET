// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "ForgeInteractionComponent.generated.h"

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FForgeInteractedSignature, AActor*, Target);

/** Kameranın baktığı yöne iz düşümü yapar ve IForgeInteractable uygulayan aktörü odaklar. */
UCLASS(ClassGroup = (Forge), meta = (BlueprintSpawnableComponent))
class {{API}} UForgeInteractionComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UForgeInteractionComponent();

	virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

	UFUNCTION(BlueprintCallable, Category = "Forge|Interaction")
	void Interact();

	UFUNCTION(BlueprintPure, Category = "Forge|Interaction")
	AActor* GetFocusedActor() const { return FocusedActor.Get(); }

	UFUNCTION(BlueprintPure, Category = "Forge|Interaction")
	FText GetFocusedPrompt() const;

	/** Kameradan karaktere olan mesafeye eklenen etkileşim menzili (cm). */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Interaction")
	float InteractionRange = 250.f;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Interaction")
	FForgeInteractedSignature OnInteracted;

private:
	TWeakObjectPtr<AActor> FocusedActor;
};
