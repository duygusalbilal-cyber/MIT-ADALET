// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeEvidenceSubsystem.h"

bool UForgeEvidenceSubsystem::AddEvidence(FName EvidenceId, const FText& Title, const FText& Description)
{
	if (EvidenceId.IsNone() || HasEvidence(EvidenceId))
	{
		return false;
	}
	FForgeEvidence Item;
	Item.EvidenceId = EvidenceId;
	Item.Title = Title;
	Item.Description = Description;
	Item.FoundAt = FDateTime::Now();
	Evidence.Add(Item);
	OnEvidenceAdded.Broadcast(EvidenceId);
	return true;
}

bool UForgeEvidenceSubsystem::HasEvidence(FName EvidenceId) const
{
	return Evidence.ContainsByPredicate([EvidenceId](const FForgeEvidence& E) { return E.EvidenceId == EvidenceId; });
}

void UForgeEvidenceSubsystem::RestoreEvidence(const TArray<FForgeEvidence>& Records)
{
	Evidence.Reset();
	for (const FForgeEvidence& R : Records)
	{
		if (!R.EvidenceId.IsNone() && !HasEvidence(R.EvidenceId))
		{
			Evidence.Add(R);
		}
	}
}

void UForgeEvidenceSubsystem::RegisterMatch(FName A, FName B, const FText& Conclusion)
{
	if (A.IsNone() || B.IsNone())
	{
		return;
	}
	FForgeEvidenceMatch M;
	M.A = A;
	M.B = B;
	M.Conclusion = Conclusion;
	Matches.Add(M);
}

bool UForgeEvidenceSubsystem::CompareEvidence(FName A, FName B, FText& OutConclusion)
{
	OutConclusion = FText::GetEmpty();
	bool bMatched = false;
	if (HasEvidence(A) && HasEvidence(B))
	{
		for (const FForgeEvidenceMatch& M : Matches)
		{
			if ((M.A == A && M.B == B) || (M.A == B && M.B == A))
			{
				OutConclusion = M.Conclusion;
				bMatched = true;
				break;
			}
		}
	}
	OnEvidenceCompared.Broadcast(A, B, bMatched);
	return bMatched;
}
