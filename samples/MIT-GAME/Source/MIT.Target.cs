// Unreal Game Forge tarafından üretildi.
using UnrealBuildTool;
using System.Collections.Generic;

public class MITTarget : TargetRules
{
	public MITTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("MIT");
	}
}
