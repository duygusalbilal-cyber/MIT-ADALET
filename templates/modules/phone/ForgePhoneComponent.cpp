// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgePhoneComponent.h"

void UForgePhoneComponent::ReceiveMessage(const FText& From, const FText& Body)
{
	FForgePhoneMessage M;
	M.From = From;
	M.Body = Body;
	M.bRead = bOpen;
	Messages.Add(M);
	OnMessageReceived.Broadcast(M);
}

void UForgePhoneComponent::TogglePhone()
{
	bOpen = !bOpen;
	if (bOpen)
	{
		for (FForgePhoneMessage& M : Messages)
		{
			M.bRead = true;
		}
	}
}

int32 UForgePhoneComponent::GetUnreadCount() const
{
	int32 Count = 0;
	for (const FForgePhoneMessage& M : Messages)
	{
		Count += M.bRead ? 0 : 1;
	}
	return Count;
}

void UForgePhoneComponent::SetMessages(const TArray<FForgePhoneMessage>& NewMessages)
{
	Messages = NewMessages;
}
