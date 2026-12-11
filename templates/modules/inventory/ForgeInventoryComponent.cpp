// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeInventoryComponent.h"

bool UForgeInventoryComponent::AddItem(FName ItemId, int32 Count)
{
	if (ItemId.IsNone() || Count <= 0)
	{
		return false;
	}
	for (FForgeItemStack& Stack : Items)
	{
		if (Stack.ItemId == ItemId)
		{
			Stack.Count += Count;
			OnInventoryChanged.Broadcast();
			return true;
		}
	}
	if (Items.Num() >= MaxSlots)
	{
		return false;
	}
	FForgeItemStack NewStack;
	NewStack.ItemId = ItemId;
	NewStack.Count = Count;
	Items.Add(NewStack);
	OnInventoryChanged.Broadcast();
	return true;
}

bool UForgeInventoryComponent::RemoveItem(FName ItemId, int32 Count)
{
	const int32 Index = Items.IndexOfByPredicate([ItemId](const FForgeItemStack& S) { return S.ItemId == ItemId; });
	if (Index == INDEX_NONE || Count <= 0 || Items[Index].Count < Count)
	{
		return false;
	}
	Items[Index].Count -= Count;
	if (Items[Index].Count == 0)
	{
		Items.RemoveAt(Index);
	}
	OnInventoryChanged.Broadcast();
	return true;
}

int32 UForgeInventoryComponent::GetCount(FName ItemId) const
{
	const FForgeItemStack* Found = Items.FindByPredicate([ItemId](const FForgeItemStack& S) { return S.ItemId == ItemId; });
	return Found ? Found->Count : 0;
}

void UForgeInventoryComponent::SetItems(const TArray<FForgeItemStack>& NewItems)
{
	Items.Reset();
	for (const FForgeItemStack& S : NewItems)
	{
		if (!S.ItemId.IsNone() && S.Count > 0)
		{
			Items.Add(S);
		}
	}
	OnInventoryChanged.Broadcast();
}
