// Unreal Game Forge 0.1.0 tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Engine/GameInstance.h"
#include "MITGameInstance.generated.h"

/** Kayıt/yükleme. Kayıt dosyaları Saved/SaveGames altında tutulur. */
UCLASS()
class MIT_API UMITGameInstance : public UGameInstance
{
	GENERATED_BODY()

public:
	UFUNCTION(BlueprintCallable, Category = "Forge|Save")
	bool SaveProgress(const FString& SlotName);

	/** Aynı haritadaysa durumu hemen uygular. Kayıt başka bir haritadaysa bunu loglar (harita geçişi bu sürümde otomatik değil). */
	UFUNCTION(BlueprintCallable, Category = "Forge|Save")
	bool LoadProgress(const FString& SlotName);

	UFUNCTION(BlueprintPure, Category = "Forge|Save")
	bool HasSave(const FString& SlotName) const;
};
