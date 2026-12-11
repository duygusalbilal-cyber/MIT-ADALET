// Unreal Game Forge tarafından üretildi.
using UnrealBuildTool;
using System.Collections.Generic;

public class MITEditorTarget : TargetRules
{
	public MITEditorTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("MIT");
	}
}
