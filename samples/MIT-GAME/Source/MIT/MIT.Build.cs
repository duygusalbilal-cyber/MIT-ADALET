// Unreal Game Forge tarafından üretildi. Bu dosyayı değiştirirseniz Forge yeniden üretmez, size bildirir.
using UnrealBuildTool;

public class MIT : ModuleRules
{
	public MIT(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "InputCore", "EnhancedInput", "AIModule", "NavigationSystem", "ChaosVehicles", "PhysicsCore" });
	}
}
