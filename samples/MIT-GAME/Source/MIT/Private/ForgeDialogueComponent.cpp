// Unreal Game Forge 0.1.0 tarafından üretildi.
#include "ForgeDialogueComponent.h"
#include "MITHUD.h"
#include "Engine/World.h"
#include "Engine/GameInstance.h"
#include "GameFramework/PlayerController.h"
#include "TimerManager.h"
#include "ForgeQuestSubsystem.h"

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
		if (AMITHUD* Hud = Cast<AMITHUD>(PC->GetHUD()))
		{
			Hud->ShowSubtitle(Line.Speaker, Line.Line, Line.Duration);
		}
	}
	if (!Line.QuestToStart.IsNone())
	{
		if (UForgeQuestSubsystem* Quests = GetWorld()->GetGameInstance()->GetSubsystem<UForgeQuestSubsystem>())
		{
			Quests->StartQuest(Line.QuestToStart, 1);
		}
	}
	GetWorld()->GetTimerManager().SetTimer(AdvanceTimer, this, &UForgeDialogueComponent::Advance, FMath::Max(0.5f, Line.Duration), false);
}
