using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;

public class ArcadeMachineJoystick : HandHold, ISnapTurnOverride, IArcadeInputSource
{
	private XRNode xrNode;

	private ArcadeMachineJoystickNetworkState channel;

	private GorillaSnapTurn snapTurn;

	private bool snapTurnOverride;

	public bool heldByLocalPlayer { get; private set; }

	public bool IsHeldRightHanded
	{
		get
		{
			if (heldByLocalPlayer)
			{
				return xrNode == XRNode.RightHand;
			}
			return false;
		}
	}

	public bool IsHeld => heldByLocalPlayer;

	public void BindChannel(ArcadeMachineJoystickNetworkState newChannel)
	{
		if (channel == newChannel)
		{
			return;
		}
		UnbindChannel();
		channel = newChannel;
		if (!(channel == null))
		{
			channel.BindInputSource(this);
			if (heldByLocalPlayer)
			{
				channel.RequestControl();
			}
		}
	}

	public void UnbindChannel()
	{
		if (!(channel == null))
		{
			channel.UnbindInputSource(this);
			channel = null;
		}
	}

	public void BindController(bool leftHand)
	{
		xrNode = (leftHand ? XRNode.LeftHand : XRNode.RightHand);
		heldByLocalPlayer = true;
		if (!leftHand)
		{
			if (!snapTurn)
			{
				snapTurn = GorillaTagger.Instance.GetComponent<GorillaSnapTurn>();
			}
			if (snapTurn != null)
			{
				snapTurnOverride = true;
				snapTurn.SetTurningOverride(this);
			}
		}
		if (channel != null)
		{
			channel.RequestControl();
		}
	}

	public void UnbindController()
	{
		heldByLocalPlayer = false;
		if (snapTurnOverride)
		{
			snapTurnOverride = false;
			snapTurn.UnsetTurningOverride(this);
		}
	}

	public new void OnDisable()
	{
		base.OnDisable();
		UnbindController();
	}

	public ArcadeButtons ReadButtons()
	{
		ArcadeButtons arcadeButtons = (ArcadeButtons)0;
		if (heldByLocalPlayer)
		{
			arcadeButtons |= ArcadeButtons.GRAB;
			if (ControllerInputPoller.Primary2DAxis(xrNode).y > 0.5f)
			{
				arcadeButtons |= ArcadeButtons.UP;
			}
			if (ControllerInputPoller.Primary2DAxis(xrNode).y < -0.5f)
			{
				arcadeButtons |= ArcadeButtons.DOWN;
			}
			if (ControllerInputPoller.Primary2DAxis(xrNode).x < -0.5f)
			{
				arcadeButtons |= ArcadeButtons.LEFT;
			}
			if (ControllerInputPoller.Primary2DAxis(xrNode).x > 0.5f)
			{
				arcadeButtons |= ArcadeButtons.RIGHT;
			}
			if (ControllerInputPoller.PrimaryButtonPress(xrNode))
			{
				arcadeButtons |= ArcadeButtons.B0;
			}
			if (ControllerInputPoller.SecondaryButtonPress(xrNode))
			{
				arcadeButtons |= ArcadeButtons.B1;
			}
			if (ControllerInputPoller.TriggerFloat(xrNode) > 0.5f)
			{
				arcadeButtons |= ArcadeButtons.TRIGGER;
			}
		}
		return arcadeButtons;
	}

	public void ForceRelease()
	{
		heldByLocalPlayer = false;
	}

	public bool TurnOverrideActive()
	{
		return snapTurnOverride;
	}

	public override bool CanBeGrabbed(GorillaGrabber grabber)
	{
		return true;
	}
}
