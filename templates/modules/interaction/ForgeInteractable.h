// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "UObject/Interface.h"
#include "ForgeInteractable.generated.h"

UINTERFACE(MinimalAPI, Blueprintable)
class UForgeInteractable : public UInterface
{
	GENERATED_BODY()
};

/** Oyuncunun E ile etkileşebileceği her aktör bu arayüzü uygular (C++ veya Blueprint). */
class {{API}} IForgeInteractable
{
	GENERATED_BODY()

public:
	UFUNCTION(BlueprintNativeEvent, BlueprintCallable, Category = "Forge|Interaction")
	void Interact(AActor* InstigatorActor);

	UFUNCTION(BlueprintNativeEvent, BlueprintCallable, Category = "Forge|Interaction")
	FText GetInteractionPrompt() const;
};
