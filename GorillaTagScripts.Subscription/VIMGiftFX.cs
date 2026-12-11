using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GorillaTagScripts.Subscription;

public class VIMGiftFX : MonoBehaviour
{
	private enum FXKind
	{
		Deploy,
		Claim,
		Received
	}

	private struct FXRequest
	{
		public FXKind Kind;

		public NetPlayer Gifter;
	}

	private class Aura
	{
		public NetPlayer Gifter;

		public VRRig Rig;

		public GameObject Instance;

		public float EndTime;
	}

	[Header("Deploy (around the gifter)")]
	[SerializeField]
	private GameObject _deployFX;

	[SerializeField]
	private AudioClip _deploySound;

	[SerializeField]
	private float _deployDuration = 3f;

	[Header("Claim pulse (around the gifter, once per claimed gift)")]
	[SerializeField]
	private GameObject _claimPulseFX;

	[SerializeField]
	private AudioClip _claimSound;

	[SerializeField]
	private float _claimPulseDuration = 1f;

	[Header("Received (around each player who got a gift)")]
	[SerializeField]
	private GameObject _receivedFX;

	[SerializeField]
	private AudioClip _receivedSound;

	[SerializeField]
	private float _receivedDuration = 3f;

	[Header("Aura (around the gifter for a while after deploying)")]
	[Tooltip("Copied for each gifter, so several can have one at once. Should loop.")]
	[SerializeField]
	private GameObject _auraFX;

	[SerializeField]
	private float _auraDuration = 300f;

	[Header("Audio")]
	[Tooltip("Moved to the gifter for positional sounds. Keep it on its own object, not one of the FX.")]
	[SerializeField]
	private AudioSource _audioSource;

	[Header("Timing")]
	[Tooltip("The local gift and claim notifications can beat the deploy notification. Wait this long for the deploy FX to go first.")]
	[SerializeField]
	private float _receivedWaitForDeploySeconds = 3f;

	[Tooltip("Claims this soon after a deploy play straight away instead of waiting for one.")]
	[SerializeField]
	private float _deployRecentSeconds = 10f;

	[SerializeField]
	private int _maxQueued = 30;

	[Tooltip("The Meta store overlay takes focus during a purchase, and getting it back costs a few large frames. FX wait this long after focus returns so they don't stutter through them.")]
	[SerializeField]
	private float _focusSettleSeconds = 1.25f;

	private VIMGiftSubManager _manager;

	private readonly Queue<FXRequest> _queue = new Queue<FXRequest>();

	private Coroutine _runner;

	private Coroutine _receivedWait;

	private bool _receivedPending;

	private readonly List<NetPlayer> _heldClaims = new List<NetPlayer>();

	private Coroutine _claimWait;

	private float _lastDeployTime = float.NegativeInfinity;

	private float _focusReturnedTime = float.NegativeInfinity;

	private readonly Dictionary<GameObject, (Vector3 position, Quaternion rotation)> _fxOffsets = new Dictionary<GameObject, (Vector3, Quaternion)>();

	private readonly Dictionary<int, Aura> _auras = new Dictionary<int, Aura>();

	private readonly List<int> _expiredAuras = new List<int>();

	private void Awake()
	{
		GameObject[] array = new GameObject[3] { _deployFX, _claimPulseFX, _receivedFX };
		foreach (GameObject gameObject in array)
		{
			if (gameObject != null)
			{
				_fxOffsets[gameObject] = (gameObject.transform.localPosition, gameObject.transform.localRotation);
			}
		}
	}

	private void OnEnable()
	{
		HideAllFX();
		if (_auraFX != null)
		{
			_auraFX.SetActive(value: false);
		}
		RoomSystem.LeftRoomEvent += new Action(OnLeftRoom);
		StartCoroutine(ConnectToManager());
		_runner = StartCoroutine(RunQueue());
	}

	private void OnDisable()
	{
		RoomSystem.LeftRoomEvent -= new Action(OnLeftRoom);
		if (_manager != null)
		{
			UnsubscribeFromManager();
			_manager = null;
		}
		StopAllCoroutines();
		Clear();
	}

	private void OnApplicationFocus(bool hasFocus)
	{
		if (hasFocus)
		{
			_focusReturnedTime = Time.unscaledTime;
		}
	}

	private IEnumerator ConnectToManager()
	{
		while (VIMGiftSubManager.Instance == null)
		{
			yield return null;
		}
		_manager = VIMGiftSubManager.Instance;
		SubscribeToManager();
	}

	private void SubscribeToManager()
	{
		_manager.LocalPlayerPurchasedGifts += OnLocalPlayerPurchasedGifts;
		_manager.AnyPlayerPurchasedGifts += OnAnyPlayerPurchasedGifts;
		_manager.GiftsDeployedInRoom += OnGiftsDeployed;
		_manager.OtherPlayerReceivedLocalGift += OnLocalGiftClaimed;
		_manager.GiftClaimedInRoom += OnGiftClaimedInRoom;
		_manager.LocalPlayerReceivedGift += OnLocalPlayerReceivedGift;
		_manager.OtherPlayerReceivedGift += OnOtherPlayerReceivedGift;
		_manager.EarlierGifterInRoom += OnEarlierGifterInRoom;
		_manager.GifterWentAnonymous += StopAura;
	}

	private void UnsubscribeFromManager()
	{
		_manager.LocalPlayerPurchasedGifts -= OnLocalPlayerPurchasedGifts;
		_manager.AnyPlayerPurchasedGifts -= OnAnyPlayerPurchasedGifts;
		_manager.GiftsDeployedInRoom -= OnGiftsDeployed;
		_manager.OtherPlayerReceivedLocalGift -= OnLocalGiftClaimed;
		_manager.GiftClaimedInRoom -= OnGiftClaimedInRoom;
		_manager.LocalPlayerReceivedGift -= OnLocalPlayerReceivedGift;
		_manager.OtherPlayerReceivedGift -= OnOtherPlayerReceivedGift;
		_manager.EarlierGifterInRoom -= OnEarlierGifterInRoom;
		_manager.GifterWentAnonymous -= StopAura;
	}

	private void OnLeftRoom()
	{
		if (_runner != null)
		{
			StopCoroutine(_runner);
		}
		Clear();
		_runner = StartCoroutine(RunQueue());
	}

	private void Clear()
	{
		if (_receivedWait != null)
		{
			StopCoroutine(_receivedWait);
			_receivedWait = null;
		}
		if (_claimWait != null)
		{
			StopCoroutine(_claimWait);
			_claimWait = null;
		}
		_heldClaims.Clear();
		_lastDeployTime = float.NegativeInfinity;
		_receivedPending = false;
		_queue.Clear();
		ClearAuras();
		HideAllFX();
	}

	private void OnAnyPlayerPurchasedGifts(NetPlayer gifter)
	{
		if (gifter != null)
		{
			Enqueue(FXKind.Deploy, gifter);
			StartAura(gifter, _auraDuration);
		}
	}

	private void OnLocalPlayerPurchasedGifts()
	{
		if (_manager.LastDeployAnonymous)
		{
			Enqueue(FXKind.Deploy, NetworkSystem.Instance.LocalPlayer);
		}
	}

	private void OnGiftsDeployed(int deployedCount, NetPlayer gifter)
	{
		_lastDeployTime = Time.unscaledTime;
		if (_receivedPending)
		{
			EnqueueReceived();
		}
		FlushHeldClaims();
	}

	private void OnEarlierGifterInRoom(NetPlayer gifter, float secondsSinceDeploy)
	{
		StartAura(gifter, _auraDuration - secondsSinceDeploy);
	}

	private void OnGiftClaimedInRoom(NetPlayer gifter)
	{
		EnqueueClaim(gifter);
	}

	private void OnLocalGiftClaimed()
	{
		EnqueueClaim(NetworkSystem.Instance.LocalPlayer);
	}

	private void OnLocalPlayerReceivedGift()
	{
		if (!_receivedPending)
		{
			_receivedPending = true;
			_receivedWait = StartCoroutine(WaitForDeployThenReceive());
		}
	}

	private void OnOtherPlayerReceivedGift(NetPlayer recipient)
	{
		Enqueue(FXKind.Received, recipient);
	}

	private IEnumerator WaitForDeployThenReceive()
	{
		yield return new WaitForSecondsRealtime(_receivedWaitForDeploySeconds);
		_receivedWait = null;
		if (_receivedPending)
		{
			EnqueueReceived();
		}
	}

	private void EnqueueReceived()
	{
		_receivedPending = false;
		if (_receivedWait != null)
		{
			StopCoroutine(_receivedWait);
			_receivedWait = null;
		}
		Enqueue(FXKind.Received, NetworkSystem.Instance.LocalPlayer);
	}

	private void EnqueueClaim(NetPlayer gifter)
	{
		if (Time.unscaledTime - _lastDeployTime <= _deployRecentSeconds)
		{
			Enqueue(FXKind.Claim, gifter);
			return;
		}
		_heldClaims.Add(gifter);
		if (_claimWait == null)
		{
			_claimWait = StartCoroutine(WaitForDeployThenFlushClaims());
		}
	}

	private IEnumerator WaitForDeployThenFlushClaims()
	{
		yield return new WaitForSecondsRealtime(_receivedWaitForDeploySeconds);
		_claimWait = null;
		FlushHeldClaims();
	}

	private void FlushHeldClaims()
	{
		if (_claimWait != null)
		{
			StopCoroutine(_claimWait);
			_claimWait = null;
		}
		foreach (NetPlayer heldClaim in _heldClaims)
		{
			Enqueue(FXKind.Claim, heldClaim);
		}
		_heldClaims.Clear();
	}

	private void Enqueue(FXKind kind, NetPlayer gifter)
	{
		if (_queue.Count < _maxQueued)
		{
			_queue.Enqueue(new FXRequest
			{
				Kind = kind,
				Gifter = gifter
			});
		}
	}

	private IEnumerator RunQueue()
	{
		while (true)
		{
			if (_queue.Count > 0)
			{
				if (!Application.isFocused || Time.unscaledTime < _focusReturnedTime + _focusSettleSeconds)
				{
					yield return null;
				}
				else
				{
					yield return Play(_queue.Dequeue());
				}
			}
			else
			{
				yield return null;
			}
		}
	}

	private IEnumerator Play(FXRequest request)
	{
		VRRig rig = GetRig(request.Gifter);
		if (!(rig == null))
		{
			var (fx, clip, time) = request.Kind switch
			{
				FXKind.Deploy => (_deployFX, _deploySound, _deployDuration), 
				FXKind.Claim => (_claimPulseFX, _claimSound, _claimPulseDuration), 
				_ => (_receivedFX, _receivedSound, _receivedDuration), 
			};
			ShowFX(fx, rig);
			PlaySound(clip, (request.Kind == FXKind.Received && request.Gifter.IsLocal) ? null : rig);
			yield return new WaitForSecondsRealtime(time);
			HideFX(fx);
		}
	}

	private static VRRig GetRig(NetPlayer player)
	{
		if (player == null || player.IsNull)
		{
			return null;
		}
		if (!player.IsLocal && !player.InRoom)
		{
			return null;
		}
		if (!VRRigCache.Instance.TryGetVrrig(player, out var playerRig))
		{
			return null;
		}
		return playerRig.Rig;
	}

	private void ShowFX(GameObject fx, VRRig rig)
	{
		if (!(fx == null))
		{
			fx.transform.SetParent(rig.transform, worldPositionStays: false);
			ApplyOffset(fx);
			fx.SetActive(value: false);
			fx.SetActive(value: true);
		}
	}

	private void HideFX(GameObject fx)
	{
		if (!(fx == null))
		{
			fx.SetActive(value: false);
			fx.transform.SetParent(base.transform, worldPositionStays: false);
			ApplyOffset(fx);
		}
	}

	private void HideAllFX()
	{
		HideFX(_deployFX);
		HideFX(_claimPulseFX);
		HideFX(_receivedFX);
	}

	private void ApplyOffset(GameObject fx)
	{
		Vector3 localPosition;
		Quaternion localRotation;
		if (_fxOffsets.TryGetValue(fx, out (Vector3, Quaternion) value))
		{
			(localPosition, localRotation) = value;
		}
		else
		{
			Vector3 zero = Vector3.zero;
			Quaternion identity = Quaternion.identity;
			localPosition = zero;
			localRotation = identity;
		}
		fx.transform.localPosition = localPosition;
		fx.transform.localRotation = localRotation;
	}

	private void PlaySound(AudioClip clip, VRRig at)
	{
		if (!(clip == null) && !(_audioSource == null))
		{
			if (at != null)
			{
				_audioSource.transform.position = at.transform.position;
				_audioSource.spatialBlend = 1f;
			}
			else
			{
				_audioSource.spatialBlend = 0f;
			}
			_audioSource.GTPlayOneShot(clip);
		}
	}

	private void StartAura(NetPlayer gifter, float seconds)
	{
		if (!(_auraFX == null) && gifter != null && !(seconds <= 0f))
		{
			if (!_auras.TryGetValue(gifter.ActorNumber, out var value))
			{
				value = new Aura
				{
					Gifter = gifter
				};
				_auras[gifter.ActorNumber] = value;
			}
			value.EndTime = Mathf.Max(value.EndTime, Time.unscaledTime + seconds);
			UpdateAura(value);
		}
	}

	private void Update()
	{
		if (_auras.Count == 0)
		{
			return;
		}
		foreach (var (item, aura2) in _auras)
		{
			if (!UpdateAura(aura2))
			{
				_expiredAuras.Add(item);
			}
		}
		foreach (int expiredAura in _expiredAuras)
		{
			DestroyAura(_auras[expiredAura]);
			_auras.Remove(expiredAura);
		}
		_expiredAuras.Clear();
	}

	private bool UpdateAura(Aura aura)
	{
		if (Time.unscaledTime >= aura.EndTime)
		{
			return false;
		}
		if (!aura.Gifter.IsLocal && !aura.Gifter.InRoom)
		{
			return false;
		}
		if (aura.Instance != null && aura.Rig != null && RigBelongsTo(aura.Rig, aura.Gifter))
		{
			return true;
		}
		DestroyAura(aura);
		aura.Rig = GetRig(aura.Gifter);
		if (aura.Rig == null)
		{
			return true;
		}
		aura.Instance = UnityEngine.Object.Instantiate(_auraFX, aura.Rig.transform, worldPositionStays: false);
		aura.Instance.name = _auraFX.name;
		aura.Instance.SetActive(value: true);
		return true;
	}

	private void StopAura(NetPlayer gifter)
	{
		if (gifter != null && _auras.Remove(gifter.ActorNumber, out var value))
		{
			DestroyAura(value);
		}
	}

	private static bool RigBelongsTo(VRRig rig, NetPlayer player)
	{
		if (!player.IsLocal)
		{
			if (rig.Creator != null)
			{
				return rig.Creator.ActorNumber == player.ActorNumber;
			}
			return false;
		}
		return true;
	}

	private static void DestroyAura(Aura aura)
	{
		if (aura.Instance != null)
		{
			UnityEngine.Object.Destroy(aura.Instance);
		}
		aura.Instance = null;
	}

	private void ClearAuras()
	{
		foreach (Aura value in _auras.Values)
		{
			DestroyAura(value);
		}
		_auras.Clear();
	}

	private static float? ParticleLength(GameObject fx)
	{
		if (fx == null)
		{
			return null;
		}
		float? result = null;
		ParticleSystem[] componentsInChildren = fx.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		foreach (ParticleSystem particleSystem in componentsInChildren)
		{
			if (PlaysWith(particleSystem.transform, fx.transform))
			{
				ParticleSystem.MainModule main = particleSystem.main;
				float b = (main.loop ? main.duration : (MaxValue(main.startDelay) + main.duration + MaxValue(main.startLifetime)));
				result = Mathf.Max(result.GetValueOrDefault(), b);
			}
		}
		return result;
	}

	private static bool PlaysWith(Transform system, Transform fx)
	{
		Transform transform = system;
		while (transform != fx)
		{
			if (!transform.gameObject.activeSelf)
			{
				return false;
			}
			transform = transform.parent;
		}
		return true;
	}

	private static float MaxValue(ParticleSystem.MinMaxCurve curve)
	{
		return curve.mode switch
		{
			ParticleSystemCurveMode.Constant => curve.constant, 
			ParticleSystemCurveMode.TwoConstants => curve.constantMax, 
			ParticleSystemCurveMode.Curve => curve.curveMultiplier * MaxValue(curve.curve), 
			_ => curve.curveMultiplier * Mathf.Max(MaxValue(curve.curveMin), MaxValue(curve.curveMax)), 
		};
	}

	private static float MaxValue(AnimationCurve curve)
	{
		float num = 0f;
		if (curve == null)
		{
			return num;
		}
		Keyframe[] keys = curve.keys;
		foreach (Keyframe keyframe in keys)
		{
			num = Mathf.Max(num, keyframe.value);
		}
		return num;
	}

	private static bool DurationMismatch(GameObject fx, float duration)
	{
		float? num = ParticleLength(fx);
		if (num.HasValue)
		{
			float valueOrDefault = num.GetValueOrDefault();
			return Mathf.Abs(valueOrDefault - duration) > 0.005f;
		}
		return false;
	}

	private static string DurationWarning(GameObject fx, float duration)
	{
		return $"{duration:0.##}s doesn't match {fx.name}'s particle systems, which take {ParticleLength(fx):0.##}s. " + "Use Match Durations To Particle Systems below to fix it.";
	}

	private bool DeployDurationMismatch()
	{
		return DurationMismatch(_deployFX, _deployDuration);
	}

	private bool ClaimPulseDurationMismatch()
	{
		return DurationMismatch(_claimPulseFX, _claimPulseDuration);
	}

	private bool ReceivedDurationMismatch()
	{
		return DurationMismatch(_receivedFX, _receivedDuration);
	}

	private string DeployDurationWarning()
	{
		return DurationWarning(_deployFX, _deployDuration);
	}

	private string ClaimPulseDurationWarning()
	{
		return DurationWarning(_claimPulseFX, _claimPulseDuration);
	}

	private string ReceivedDurationWarning()
	{
		return DurationWarning(_receivedFX, _receivedDuration);
	}

	private void MatchDurationsToParticleSystems()
	{
		_deployDuration = ParticleLength(_deployFX) ?? _deployDuration;
		_claimPulseDuration = ParticleLength(_claimPulseFX) ?? _claimPulseDuration;
		_receivedDuration = ParticleLength(_receivedFX) ?? _receivedDuration;
	}

	private void TestDeployLocal()
	{
		NetPlayer localPlayer = NetworkSystem.Instance.LocalPlayer;
		OnAnyPlayerPurchasedGifts(localPlayer);
		OnGiftsDeployed(3, localPlayer);
		for (int i = 0; i < 3; i++)
		{
			OnLocalGiftClaimed();
		}
	}

	private void TestLateJoin()
	{
		OnEarlierGifterInRoom(NetworkSystem.Instance.LocalPlayer, 240f);
	}

	private void TestReceiveFromAnonymous()
	{
		OnLocalPlayerReceivedGift();
		OnGiftsDeployed(1, null);
	}

	private void TestReceiveThenDeploy()
	{
		OnLocalPlayerReceivedGift();
		TestDeployLocal();
	}

	private void TestClaimsBeforeDeploy()
	{
		NetPlayer localPlayer = NetworkSystem.Instance.LocalPlayer;
		_lastDeployTime = float.NegativeInfinity;
		for (int i = 0; i < 3; i++)
		{
			OnLocalGiftClaimed();
		}
		OnAnyPlayerPurchasedGifts(localPlayer);
		OnGiftsDeployed(3, localPlayer);
	}
}
