using System;
using System.Collections.Generic;
using GorillaNetworking;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(PhotonView))]
public class NetworkedGatedButton : NetworkComponent
{
	[Tooltip("Optional. The button can't be pressed while any player is inside this volume")]
	[SerializeField]
	private RigEventVolume blockingArea;

	[Tooltip("The button can't be pressed while this is set. Drive it at runtime with Block, Unblock or SetBlocked, e.g. from a PlayableDirectorMonitor's OnPlayStart / OnPlayStop.")]
	[SerializeField]
	private bool blocked;

	[Tooltip("Seconds after an accepted press (or StartCooldown) before the button can be pressed again")]
	[SerializeField]
	[Min(0f)]
	private float cooldown;

	[Tooltip("Optional. Shown on while the button can be pressed, off while gated. Can be in another scene.")]
	[SerializeField]
	private XSceneRef<GorillaPressableButton> button = new XSceneRef<GorillaPressableButton>();

	[Tooltip("Takes over the button's onPressButton: a press calls Request instead, and the button's original subscribers are invoked on every client when the press is accepted, in place of OnRequestAccepted")]
	[SerializeField]
	private bool interceptButtonCallback;

	[Tooltip("Seconds after a press during which players who arrive late (joining, or a receiver's scene loading) still get OnPressElapsed. 0 = only players present for the press.")]
	[SerializeField]
	[Min(0f)]
	private float catchUpWindow;

	[SerializeField]
	private CallLimiter spamCheck = new CallLimiter(1, 1f);

	[Tooltip("Triggers on every client when a press is accepted. Local listeners are in this scene; receivers can be in other scenes. Not used while intercepting the button callback.")]
	public XSceneEvent OnRequestAccepted = new XSceneEvent();

	[Tooltip("Triggers on every client with the seconds since the accepted press, including late arrivals within catchUpWindow. Wire synced content to it, e.g. SyncedTimelineStarter.PlayFromLateSeconds.")]
	public XSceneEvent<float> OnPressElapsed = new XSceneEvent<float>();

	private float _cooldownEndTime;

	private bool _buttonConfigured;

	private bool _canRequest;

	private bool _accepting;

	private int _pressCount;

	private long _pressServerTicks;

	private bool _hasState;

	private bool _started;

	private float _lastLivePressTime = float.NegativeInfinity;

	private readonly List<(XSceneRef<XSceneEventReceiver<float>> receiver, Action onLoad)> _receiverLoadCallbacks = new List<(XSceneRef<XSceneEventReceiver<float>>, Action)>();

	private GorillaPressableButton _interceptedButton;

	private UnityEvent _originalPress;

	private UnityEvent _forwardPress;

	private readonly List<(int index, UnityEventCallState state)> _disabledSelfCalls = new List<(int, UnityEventCallState)>();

	private const double MaxFutureSeconds = 5.0;

	private const float MaxLivePressAge = 1f;

	private const float LiveCooldownTolerance = 2f;

	private const float MinLivePressInterval = 0.5f;

	public bool HasAuthority
	{
		get
		{
			if (PhotonNetwork.InRoom)
			{
				return base.IsMine;
			}
			return true;
		}
	}

	public bool CanRequest => _canRequest;

	public bool IsBlocked
	{
		get
		{
			if (!blocked)
			{
				if ((bool)blockingArea)
				{
					return blockingArea.RigCount > 0;
				}
				return false;
			}
			return true;
		}
	}

	public float SecondsSincePress
	{
		get
		{
			if (_pressCount != 0)
			{
				return ElapsedSince(_pressServerTicks);
			}
			return -1f;
		}
	}

	private bool IsCoolingDown => Time.time < _cooldownEndTime;

	protected override void Start()
	{
		base.Start();
		if ((bool)blockingArea)
		{
			blockingArea.OnCountChanged += RefreshCanRequest;
		}
		button.AddCallbackOnLoad(UpdateButton);
		RoomSystem.LeftRoomEvent += new Action(OnLeftRoom);
		foreach (XSceneRef<XSceneEventReceiver<float>> receiver in OnPressElapsed.Receivers)
		{
			XSceneRef<XSceneEventReceiver<float>> captured = receiver;
			Action action = delegate
			{
				CatchUpReceiver(captured);
			};
			_receiverLoadCallbacks.Add((captured, action));
			captured.AddCallbackOnLoad(action);
		}
		RefreshCanRequest();
		_started = true;
		if (_pressCount != 0)
		{
			ApplyPress(live: false, ElapsedSince(_pressServerTicks), TryGetElapsed(_pressServerTicks, out var _));
		}
	}

	private void OnDestroy()
	{
		if ((bool)blockingArea)
		{
			blockingArea.OnCountChanged -= RefreshCanRequest;
		}
		button.RemoveCallbackOnLoad(UpdateButton);
		RoomSystem.LeftRoomEvent -= new Action(OnLeftRoom);
		foreach (var (xSceneRef, callback) in _receiverLoadCallbacks)
		{
			xSceneRef.RemoveCallbackOnLoad(callback);
		}
		_receiverLoadCallbacks.Clear();
		RestoreButtonCallback();
	}

	private void Update()
	{
		if (!_canRequest && _cooldownEndTime > 0f && !IsCoolingDown)
		{
			RefreshCanRequest();
		}
	}

	public void Request()
	{
		if (_canRequest)
		{
			if (HasAuthority)
			{
				Accept();
			}
			else
			{
				SendRPC("RPC_RequestPress", RpcTarget.MasterClient);
			}
		}
	}

	[PunRPC]
	public void RPC_RequestPress(PhotonMessageInfo info)
	{
		MonkeAgent.IncrementRPCCall(info, "RPC_RequestPress");
		if (HasAuthority && spamCheck.CheckCallTime(Time.unscaledTime) && !IsBlocked && !IsCoolingDown)
		{
			Accept();
		}
	}

	private void Accept()
	{
		if (!_accepting)
		{
			_pressCount++;
			_pressServerTicks = (TryGetServerNow(out var now) ? now.Ticks : 0);
			_hasState = true;
			ApplyPress(live: true, 0f);
		}
	}

	private void ApplyPress(bool live, float elapsed, bool elapsedKnown = true)
	{
		_cooldownEndTime = Time.time + Mathf.Max(0f, cooldown - elapsed);
		RefreshCanRequest();
		_accepting = true;
		try
		{
			if (live)
			{
				if (interceptButtonCallback)
				{
					_originalPress?.Invoke();
				}
				else
				{
					OnRequestAccepted.Invoke(this);
				}
			}
			if (live || (elapsedKnown && elapsed <= catchUpWindow))
			{
				OnPressElapsed.Invoke(elapsed, this);
			}
		}
		finally
		{
			_accepting = false;
		}
	}

	private void CatchUpReceiver(XSceneRef<XSceneEventReceiver<float>> receiver)
	{
		if (_pressCount != 0 && TryGetElapsed(_pressServerTicks, out var elapsed) && !(elapsed > catchUpWindow) && receiver.TryGet(out var result))
		{
			result.Invoke(elapsed);
		}
	}

	private void OnLeftRoom()
	{
		_pressCount = 0;
		_pressServerTicks = 0L;
		_hasState = false;
		_cooldownEndTime = 0f;
		_lastLivePressTime = float.NegativeInfinity;
		RefreshCanRequest();
	}

	protected override void WriteDataPUN(PhotonStream stream, PhotonMessageInfo info)
	{
		stream.SendNext(_pressCount);
		stream.SendNext(_pressServerTicks);
	}

	protected override void ReadDataPUN(PhotonStream stream, PhotonMessageInfo info)
	{
		if (info.Sender != info.photonView.Owner || !(stream.ReceiveNext() is int num) || !(stream.ReceiveNext() is long num2) || !IsPlausiblePressTime(num2) || (_hasState && num == _pressCount))
		{
			return;
		}
		bool flag = _hasState;
		_hasState = true;
		_pressCount = num;
		_pressServerTicks = num2;
		if (!_started || num == 0)
		{
			return;
		}
		float elapsed;
		bool elapsedKnown = TryGetElapsed(num2, out elapsed);
		if (flag && elapsed > 1f)
		{
			flag = false;
		}
		if ((!flag || !(_cooldownEndTime - Time.time > 2f)) && (!flag || !(Time.time - _lastLivePressTime < 0.5f)))
		{
			if (flag)
			{
				_lastLivePressTime = Time.time;
			}
			ApplyPress(flag, elapsed, elapsedKnown);
		}
	}

	private static bool IsPlausiblePressTime(long ticks)
	{
		if (ticks == 0L)
		{
			return true;
		}
		if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
		{
			return false;
		}
		if (!TryGetServerNow(out var now))
		{
			return true;
		}
		return (new DateTime(ticks) - now).TotalSeconds <= 5.0;
	}

	private static float ElapsedSince(long serverTicks)
	{
		TryGetElapsed(serverTicks, out var elapsed);
		return elapsed;
	}

	private static bool TryGetElapsed(long serverTicks, out float elapsed)
	{
		elapsed = 0f;
		if (serverTicks <= 0 || serverTicks > DateTime.MaxValue.Ticks || !TryGetServerNow(out var now))
		{
			return false;
		}
		double totalSeconds = (now - new DateTime(serverTicks)).TotalSeconds;
		elapsed = ((totalSeconds <= 0.0) ? 0f : ((float)Math.Min(totalSeconds, 3.4028234663852886E+38)));
		return true;
	}

	private static bool TryGetServerNow(out DateTime now)
	{
		now = default(DateTime);
		if (GorillaComputer.instance == null)
		{
			return false;
		}
		now = GorillaComputer.instance.GetServerTime();
		return now.Year >= 2000;
	}

	public void Block()
	{
		SetBlocked(value: true);
	}

	public void Unblock()
	{
		SetBlocked(value: false);
	}

	public void SetBlocked(bool value)
	{
		blocked = value;
		RefreshCanRequest();
	}

	public void StartCooldown()
	{
		_cooldownEndTime = Time.time + cooldown;
		RefreshCanRequest();
	}

	private void RefreshCanRequest()
	{
		bool flag = !IsBlocked && !IsCoolingDown;
		if (!_buttonConfigured || _canRequest != flag)
		{
			_buttonConfigured = true;
			_canRequest = flag;
			UpdateButton();
		}
	}

	private void UpdateButton()
	{
		if (button.TryGet(out var result))
		{
			if (interceptButtonCallback)
			{
				InterceptButtonCallback(result);
			}
			result.isOn = _canRequest;
			result.UpdateColor();
		}
	}

	private void InterceptButtonCallback(GorillaPressableButton pressable)
	{
		if (pressable == _interceptedButton)
		{
			return;
		}
		RestoreButtonCallback();
		_interceptedButton = pressable;
		_originalPress = pressable.onPressButton ?? new UnityEvent();
		for (int i = 0; i < _originalPress.GetPersistentEventCount(); i++)
		{
			if (!(_originalPress.GetPersistentTarget(i) != this) && !(_originalPress.GetPersistentMethodName(i) != "Request"))
			{
				_disabledSelfCalls.Add((i, _originalPress.GetPersistentListenerState(i)));
				_originalPress.SetPersistentListenerState(i, UnityEventCallState.Off);
			}
		}
		_forwardPress = new UnityEvent();
		_forwardPress.AddListener(Request);
		pressable.onPressButton = _forwardPress;
	}

	private void RestoreButtonCallback()
	{
		if ((bool)_interceptedButton && _interceptedButton.onPressButton == _forwardPress)
		{
			foreach (var (index, state) in _disabledSelfCalls)
			{
				_originalPress.SetPersistentListenerState(index, state);
			}
			_interceptedButton.onPressButton = _originalPress;
		}
		_disabledSelfCalls.Clear();
		_interceptedButton = null;
		_originalPress = null;
		_forwardPress = null;
	}
}
