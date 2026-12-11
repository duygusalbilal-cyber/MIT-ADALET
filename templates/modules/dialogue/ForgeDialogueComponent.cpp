// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeDialogueComponent.h"
#include "{{PROJECT}}HUD.h"
#include "Engine/World.h"
#include "Engine/GameInstance.h"
#include "GameFramework/PlayerController.h"
#include "TimerManager.h"
// @forge-if quest
#include "ForgeQuestSubsystem.h"
// @forge-endif

void UForgeDialogueComponent::StartDialogue()
{
	StopDialogue();
	bActive = true;
	InlineIndex = 0;
	if (DialogueTable)
	{
		CurrentRow = StartRow.IsNone() && DialogueTable->GetRowNames().Num() > 0 ? DialogueTable->GetRowNames()[0] : StartRow;
		if (const FForgeDialogueLine* Row = DialogueTable->FindRow<FForgeDialogueLine>(CurrentRow, TEXT("ForgeDialogue")))
		{
			Present(*Row);
			return;
		}
		UE_LOG(LogTemp, Warning, TEXT("[Forge] Diyalog satiri bulunamadi: %s"), *CurrentRow.ToString());
	}
	else if (InlineLines.Num() > 0)
	{
		Present(InlineLines[0]);
		return;
	}
	StopDialogue();
}

void UForgeDialogueComponent::Advance()
{
	if (!bActive)
	{
		return;
	}
	if (DialogueTable)
	{
		const FForgeDialogueLine* Current = DialogueTable->FindRow<FForgeDialogueLine>(CurrentRow, TEXT("ForgeDialogue"));
		const FName NextRow = Current ? Current->Next : NAME_None;
		const FForgeDialogueLine* NextLine = NextRow.IsNone() ? nullptr : DialogueTable->FindRow<FForgeDialogueLine>(NextRow, TEXT("ForgeDialogue"));
		if (NextLine)
		{
			CurrentRow = NextRow;
			Present(*NextLine);
			return;
		}
	}
	else if (InlineLines.IsValidIndex(InlineIndex + 1))
	{
		++InlineIndex;
		Present(InlineLines[InlineIndex]);
		return;
	}
	StopDialogue();
}

void UForgeDialogueComponent::StopDialogue()
{
	if (UWorld* World = GetWorld())
	{
		World->GetTimerManager().ClearTimer(AdvanceTimer);
	}
	if (bActive)
	{
		bActive = false;
		OnDialogueEnded.Broadcast();
	}
}

void UForgeDialogueComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	if (UWorld* World = GetWorld())
	{
		World->GetTimerManager().ClearTimer(AdvanceTimer);
	}
	Super::EndPlay(EndPlayReason);
}

void UForgeDialogueComponent::Present(const FForgeDialogueLine& Line)
{
	OnLine.Broadcast(Line);

	if (APlayerController* PC = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr)
	{
		if (A{{PROJECT}}HUD* Hud = Cast<A{{PROJECT}}HUD>(PC->GetHUD()))
		{
			Hud->ShowSubtitle(Line.Speaker, Line.Line, Line.Duration);
		}
	}
// @forge-if quest
	if (!Line.QuestToStart.IsNone())
	{
		if (UForgeQuestSubsystem* Quests = GetWorld()->GetGameInstance()->GetSubsystem<UForgeQuestSubsystem>())
		{
			Quests->StartQuest(Line.QuestToStart, 1);
		}
	}
// @forge-endif
	GetWorld()->GetTimerManager().SetTimer(AdvanceTimer, this, &UForgeDialogueComponent::Advance, FMath::Max(0.5f, Line.Duration), false);
}
