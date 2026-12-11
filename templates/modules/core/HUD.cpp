// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "{{PROJECT}}HUD.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
// @forge-if interaction
#include "ForgeInteractionComponent.h"
// @forge-endif
// @forge-if phone
#include "ForgePhoneComponent.h"
// @forge-endif

void A{{PROJECT}}HUD::ShowSubtitle(const FText& Speaker, const FText& Line, float Duration)
{
	SubtitleSpeaker = Speaker;
	SubtitleLine = Line;
	SubtitleUntil = GetWorld()->GetTimeSeconds() + FMath::Max(0.5f, Duration);
}

void A{{PROJECT}}HUD::ClearSubtitle()
{
	SubtitleUntil = 0.0;
}

void A{{PROJECT}}HUD::DrawHUD()
{
	Super::DrawHUD();
	if (!Canvas || !GEngine)
	{
		return;
	}
	UFont* Font = GEngine->GetMediumFont();
	const float CX = Canvas->ClipX * 0.5f;
	const float CY = Canvas->ClipY * 0.5f;

	if (bShowCrosshair)
	{
		DrawRect(FLinearColor(1.f, 1.f, 1.f, 0.8f), CX - 2.f, CY - 2.f, 4.f, 4.f);
	}

// @forge-if interaction
	if (APlayerController* PC = GetOwningPlayerController())
	{
		if (APawn* Pawn = PC->GetPawn())
		{
			if (UForgeInteractionComponent* Interaction = Pawn->FindComponentByClass<UForgeInteractionComponent>())
			{
				const FText Prompt = Interaction->GetFocusedPrompt();
				if (!Prompt.IsEmpty())
				{
					const FString Text = FString::Printf(TEXT("[E] %s"), *Prompt.ToString());
					float W = 0.f, H = 0.f;
					GetTextSize(Text, W, H, Font, 1.2f);
					DrawText(Text, FLinearColor::White, CX - W * 0.5f, CY + 40.f, Font, 1.2f);
				}
			}
		}
	}
// @forge-endif

// @forge-if phone
	if (APlayerController* PhonePC = GetOwningPlayerController())
	{
		if (APawn* PhonePawn = PhonePC->GetPawn())
		{
			if (UForgePhoneComponent* Phone = PhonePawn->FindComponentByClass<UForgePhoneComponent>())
			{
				if (Phone->IsOpen())
				{
					const float PX = Canvas->ClipX - 380.f;
					DrawRect(FLinearColor(0.02f, 0.03f, 0.05f, 0.9f), PX, 80.f, 340.f, 420.f);
					DrawText(TEXT("TELEFON  [T] kapat"), FLinearColor(0.3f, 0.7f, 1.f), PX + 14.f, 92.f, Font, 1.1f);
					const TArray<FForgePhoneMessage> Messages = Phone->GetMessages();
					float Y = 124.f;
					for (int32 i = Messages.Num() - 1; i >= 0 && Y < 470.f; --i)
					{
						DrawText(Messages[i].From.ToString(), FLinearColor(0.6f, 0.5f, 1.f), PX + 14.f, Y, Font, 1.f);
						DrawText(Messages[i].Body.ToString(), FLinearColor::White, PX + 14.f, Y + 18.f, Font, 1.f);
						Y += 48.f;
					}
				}
				else if (Phone->GetUnreadCount() > 0)
				{
					DrawText(FString::Printf(TEXT("[T] Telefon (%d yeni mesaj)"), Phone->GetUnreadCount()), FLinearColor(0.3f, 0.7f, 1.f), Canvas->ClipX - 300.f, 40.f, Font, 1.1f);
				}
			}
		}
	}
// @forge-endif

	if (GetWorld()->GetTimeSeconds() < SubtitleUntil && !SubtitleLine.IsEmpty())
	{
		const FString Text = SubtitleSpeaker.IsEmpty()
			? SubtitleLine.ToString()
			: FString::Printf(TEXT("%s: %s"), *SubtitleSpeaker.ToString(), *SubtitleLine.ToString());
		float W = 0.f, H = 0.f;
		GetTextSize(Text, W, H, Font, 1.4f);
		const float Y = Canvas->ClipY - 120.f;
		DrawRect(FLinearColor(0.f, 0.f, 0.f, 0.55f), CX - W * 0.5f - 16.f, Y - 8.f, W + 32.f, H + 16.f);
		DrawText(Text, FLinearColor(1.f, 0.95f, 0.8f), CX - W * 0.5f, Y, Font, 1.4f);
	}
}
