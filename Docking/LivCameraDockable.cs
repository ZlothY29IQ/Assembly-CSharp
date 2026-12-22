using Liv.Lck.GorillaTag;

namespace Docking;

public class LivCameraDockable : Dockable
{
	public override void Dock()
	{
		Dock dock = ((potentialDock != null) ? potentialDock : currentDock);
		base.Dock();
		if (dock is LivCameraDock livCameraDock)
		{
			GTLckController componentInParent = GetComponentInParent<GTLckController>();
			if (componentInParent != null)
			{
				componentInParent.ApplyCameraSettings(livCameraDock.cameraSettings);
				rotate = !componentInParent.IsTabletFollowingPlayer;
			}
		}
	}
}
