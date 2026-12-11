// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "{{PROJECT}}HUD.generated.h"

/**
 * Varlık gerektirmeyen basit HUD: altyazı, etkileşim istemi ve nişangâh Canvas ile çizilir.
 * İleride UMG widget'larıyla değiştirilebilir.
 */
UCLASS()
class {{API}} A{{PROJECT}}HUD : public AHUD
{
	GENERATED_BODY()

public:
	virtual void DrawHUD() override;

	UFUNCTION(BlueprintCallable, Category = "Forge|HUD")
	void ShowSubtitle(const FText& Speaker, const FText& Line, float Duration);

	UFUNCTION(BlueprintCallable, Category = "Forge|HUD")
	void ClearSubtitle();

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|HUD")
	bool bShowCrosshair = true;

private:
	FText SubtitleSpeaker;
	FText SubtitleLine;
	double SubtitleUntil = 0.0;
};
