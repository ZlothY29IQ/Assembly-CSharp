using UnityEngine;

public class ArcadeMachineSceneLink : MonoBehaviour
{
	[Tooltip("The network half: an ArcadeMachine (with an XSceneRefTarget) in the GorillaTag scene")]
	[SerializeField]
	private XSceneRef machineRef;

	[Tooltip("The joystick handles, in player order")]
	[SerializeField]
	private ArcadeMachineJoystick[] joysticks;

	private ArcadeMachine machine;

	private IArcadeView view;

	public ArcadeMachineJoystick GetJoystick(int player)
	{
		if (player < 0 || player >= joysticks.Length)
		{
			return null;
		}
		return joysticks[player];
	}

	private void Awake()
	{
		view = GetComponent<IArcadeView>();
		if (view == null)
		{
			Debug.LogError("ArcadeMachineSceneLink on " + name + " has no IArcadeView (e.g. MonkeClimbView) on the same GameObject", this);
		}
	}

	private void OnEnable()
	{
		if (machineRef.TryResolve(out ArcadeMachine result) && result != null)
		{
			Bind(result);
		}
		else
		{
			machineRef.AddCallbackOnLoad(OnMachineSceneLoaded);
		}
	}

	private void OnDisable()
	{
		machineRef.RemoveCallbackOnLoad(OnMachineSceneLoaded);
		Unbind();
	}

	private void OnMachineSceneLoaded()
	{
		if (machineRef.TryResolve(out ArcadeMachine result) && result != null)
		{
			Bind(result);
		}
	}

	private void Bind(ArcadeMachine newMachine)
	{
		if (machine == newMachine)
		{
			return;
		}
		Unbind();
		machine = newMachine;
		ArcadeMachineJoystickNetworkState[] inputChannels = machine.InputChannels;
		if (inputChannels.Length != joysticks.Length)
		{
			Debug.LogWarning($"ArcadeMachineSceneLink on {name} has {joysticks.Length} joysticks, but {machine.name} has {inputChannels.Length} input channels", this);
		}
		for (int i = 0; i < joysticks.Length; i++)
		{
			if (joysticks[i] != null)
			{
				joysticks[i].BindChannel((i < inputChannels.Length) ? inputChannels[i] : null);
			}
		}
		view?.Bind(machine, this);
	}

	private void Unbind()
	{
		if (machine == null)
		{
			return;
		}
		view?.Unbind();
		ArcadeMachineJoystick[] array = joysticks;
		foreach (ArcadeMachineJoystick arcadeMachineJoystick in array)
		{
			if (arcadeMachineJoystick != null)
			{
				arcadeMachineJoystick.UnbindChannel();
			}
		}
		machine = null;
	}
}
