using System;
using System.Collections;
using GorillaLocomotion;
using Liv.Lck;
using Liv.Lck.Cosmetics;
using Liv.Lck.GorillaTag;
using Liv.Lck.UI;
using UnityEngine;
using UnityEngine.XR;

public class LckBodyCameraSpawner : MonoBehaviourTick
{
	public enum CameraState
	{
		CameraDisabled,
		CameraOnNeck,
		CameraSpawned
	}

	public enum CameraPosition
	{
		CameraDefault,
		CameraSlingshot,
		NotVisible
	}

	public delegate void CameraStateDelegate(CameraState state);

	[SerializeField]
	private GameObject _cameraSpawnPrefab;

	[SerializeField]
	private Transform _cameraSpawnParentTransform;

	[SerializeField]
	private Transform _cameraModelOriginTransform;

	[SerializeField]
	private Transform _cameraModelTransform;

	[SerializeField]
	private LckDirectGrabbable _cameraModelGrabbable;

	[SerializeField]
	private Transform _cameraPositionDefault;

	[SerializeField]
	private Transform _cameraPositionSlingshot;

	private Vector3 _chestSpawnRotationOffset = new Vector3(90f, 0f, 0f);

	private Vector3 _rightHandSpawnOffsetAndroid = new Vector3(-0.265f, 0.02f, -0.065f);

	private Vector3 _leftHandSpawnOffsetAndroid = new Vector3(0.245f, 0.022f, -0.12f);

	private Vector3 _rotationOffsetAndroid = new Vector3(-90f, 60f, 125f);

	private Vector3 _rotationOffsetWindows = new Vector3(-70f, -180f, 0f);

	private Vector3 _rightHandSpawnOffsetWindows = new Vector3(-0.23f, -0.035f, -0.225f);

	private Vector3 _leftHandSpawnOffsetWindows = new Vector3(0.23f, -0.035f, -0.225f);

	[SerializeField]
	private float _activateDistance = 0.25f;

	[SerializeField]
	private float _snapToNeckDistance = 6f;

	[Tooltip("How long after a zone change the tablet is checked for being too far away. Keeps the check from staying armed forever.")]
	[SerializeField]
	private float _snapToNeckCheckWindowSeconds = 3f;

	[Header("Preview")]
	[Tooltip("The tablet preview (a second scene render) only runs while its screen is within this angle of where the headset looks and facing it.")]
	[SerializeField]
	private float _previewViewConeDegrees = 65f;

	[Tooltip("How long the preview keeps rendering after the screen leaves view, so glancing away and back doesn't show a frozen frame.")]
	[SerializeField]
	private float _previewHoldSeconds = 0.5f;

	[SerializeField]
	private LineRenderer _cameraStrapRenderer;

	[SerializeField]
	private Transform[] _cameraStrapPoints;

	[SerializeField]
	private Color _normalColor = Color.red;

	[SerializeField]
	private Color _ghostColor = Color.gray;

	[Header("Cosmetics References")]
	[SerializeField]
	private GtDummyTablet _dummyTablet;

	[SerializeField]
	private LckGameObjectSwapCosmetic _swapTablet;

	[SerializeField]
	private LckGameObjectSwapCosmetic _swapEmobi;

	private Transform _followTransform;

	private Vector3[] _cameraStrapPositions;

	private TabletSpawnInstance _tabletSpawnInstance;

	private VRRig _localRig;

	private bool _shouldMoveCameraToNeck;

	private float _moveCameraToNeckCheckEndTime;

	private CameraMode? _returnToCameraMode;

	private bool _isPreviewActive = true;

	private float _previewVisibleUntil;

	private OVRManager.FoveatedRenderingLevel? _foveationToRestore;

	private bool _restoreToChestPending;

	private CameraState _cameraState;

	private bool _isInitialized;

	private CameraPosition _cameraPosition;

	public TabletSpawnInstance tabletSpawnInstance => _tabletSpawnInstance;

	public CameraState cameraState
	{
		get
		{
			return _cameraState;
		}
		set
		{
			switch (value)
			{
			case CameraState.CameraDisabled:
				cameraPosition = CameraPosition.NotVisible;
				_tabletSpawnInstance.uiVisible = false;
				_tabletSpawnInstance.cameraActive = false;
				ResetCameraModel();
				cameraVisible = false;
				_shouldMoveCameraToNeck = false;
				break;
			case CameraState.CameraOnNeck:
				cameraPosition = CameraPosition.CameraDefault;
				if ((bool)_tabletSpawnInstance.Controller.GtColliderTriggerProcessorsGroup.GetCurrentTriggerProcessor())
				{
					_tabletSpawnInstance.Controller.GtColliderTriggerProcessorsGroup.GetCurrentTriggerProcessor().ResetToDefaultAndTriggerButton();
					_tabletSpawnInstance.Controller.GtColliderTriggerProcessorsGroup.ClearAllTriggers();
				}
				_tabletSpawnInstance.uiVisible = false;
				_tabletSpawnInstance.cameraActive = true;
				ResetCameraModel();
				SetPreviewActive(isActive: false);
				cameraVisible = true;
				_shouldMoveCameraToNeck = false;
				_dummyTablet.SetDummyTabletBodyState(isActive: true);
				break;
			case CameraState.CameraSpawned:
				cameraPosition = CameraPosition.CameraDefault;
				_tabletSpawnInstance.uiVisible = true;
				_tabletSpawnInstance.cameraActive = true;
				SetPreviewActive(isActive: true);
				_previewVisibleUntil = Time.time + _previewHoldSeconds;
				ResetCameraModel();
				cameraVisible = true;
				_shouldMoveCameraToNeck = false;
				_dummyTablet.SetDummyTabletBodyState(isActive: false);
				break;
			}
			_cameraState = value;
			if (value != CameraState.CameraDisabled)
			{
				SaveCameraWorn(isWorn: true);
			}
			OnCameraStateChange?.Invoke(_cameraState);
		}
	}

	public CameraPosition cameraPosition
	{
		get
		{
			return _cameraPosition;
		}
		set
		{
			if (_cameraModelTransform != null && _cameraPosition != value)
			{
				switch (value)
				{
				case CameraPosition.CameraDefault:
					ChangeCameraModelParent(_cameraPositionDefault);
					_cameraPosition = CameraPosition.CameraDefault;
					break;
				case CameraPosition.CameraSlingshot:
					ChangeCameraModelParent(_cameraPositionSlingshot);
					_cameraPosition = CameraPosition.CameraSlingshot;
					break;
				case CameraPosition.NotVisible:
					break;
				}
			}
		}
	}

	private bool cameraVisible
	{
		get
		{
			return _cameraModelTransform.gameObject.activeSelf;
		}
		set
		{
			_cameraModelTransform.gameObject.SetActive(value);
			_cameraStrapRenderer.enabled = value;
		}
	}

	public static event CameraStateDelegate OnCameraStateChange;

	public void SetFollowTransform(Transform transform)
	{
		_followTransform = transform;
	}

	private void SetPreviewActive(bool isActive)
	{
		_isPreviewActive = isActive;
		LckResult<LckService> service = LckService.GetService();
		if (!service.Success)
		{
			Debug.LogError("LCK Could not get Service" + service.Error.ToString());
		}
		else
		{
			service.Result?.SetPreviewActive(isActive);
		}
	}

	private void UpdatePreviewVisibility()
	{
		if (IsTabletScreenVisible())
		{
			_previewVisibleUntil = Time.time + _previewHoldSeconds;
		}
		bool flag = Time.time < _previewVisibleUntil;
		if (flag != _isPreviewActive)
		{
			SetPreviewActive(flag);
		}
	}

	private void UpdateFoveationForHeadsetCapture()
	{
		GTLckController controller = _tabletSpawnInstance.Controller;
		bool flag = _cameraState != CameraState.CameraDisabled && controller != null && controller.CurrentCameraMode == CameraMode.Headset;
		SetFoveationOverridden(flag && (_isPreviewActive || IsCapturing()));
	}

	private static bool IsCapturing()
	{
		return LckService.GetService().Result?.IsCapturing().Result ?? false;
	}

	private void SetFoveationOverridden(bool isOverridden)
	{
		if (isOverridden != _foveationToRestore.HasValue && Application.platform == RuntimePlatform.Android && !(OVRManager.instance == null))
		{
			if (isOverridden)
			{
				_foveationToRestore = OVRManager.foveatedRenderingLevel;
				OVRManager.foveatedRenderingLevel = OVRManager.FoveatedRenderingLevel.Off;
			}
			else
			{
				OVRManager.foveatedRenderingLevel = _foveationToRestore.Value;
				_foveationToRestore = null;
			}
		}
	}

	private bool IsTabletScreenVisible()
	{
		LckPhotoModeController photoModeController = _tabletSpawnInstance.photoModeController;
		if (photoModeController != null && photoModeController.IsSequenceRunning)
		{
			return true;
		}
		Transform screenTransform = _tabletSpawnInstance.screenTransform;
		if (screenTransform == null || !GtTag.TryGetTransform(GtTagType.HMD, out var transform))
		{
			return true;
		}
		Vector3 vector = screenTransform.position - transform.position;
		float magnitude = vector.magnitude;
		if (magnitude < 0.01f)
		{
			return true;
		}
		Vector3 rhs = vector / magnitude;
		if (Vector3.Dot(screenTransform.forward, rhs) > 0.2f)
		{
			return false;
		}
		return Vector3.Dot(transform.forward, rhs) >= Mathf.Cos(_previewViewConeDegrees * (MathF.PI / 180f));
	}

	private void Awake()
	{
		_tabletSpawnInstance = new TabletSpawnInstance(_cameraSpawnPrefab, _cameraSpawnParentTransform);
		_restoreToChestPending = PlayerPrefFlags.Check(PlayerPrefFlags.Flag.LIV_CAMERA_WORN);
	}

	private static void SaveCameraWorn(bool isWorn)
	{
		if (PlayerPrefFlags.Check(PlayerPrefFlags.Flag.LIV_CAMERA_WORN) != isWorn)
		{
			PlayerPrefFlags.Set(PlayerPrefFlags.Flag.LIV_CAMERA_WORN, isWorn);
			PlayerPrefs.Save();
		}
	}

	public void ReturnToWallHook()
	{
		cameraState = CameraState.CameraDisabled;
		SaveCameraWorn(isWorn: false);
	}

	private void TryRestoreToChest()
	{
		if (_cameraState != CameraState.CameraDisabled)
		{
			_restoreToChestPending = false;
		}
		else if (!(GTPlayer.Instance == null) && GorillaTagger.hasInstance && !(GetLocalRig() == null))
		{
			_restoreToChestPending = false;
			_tabletSpawnInstance.SpawnCamera();
			_tabletSpawnInstance.SetLocalScale(Vector3.one);
			cameraState = CameraState.CameraOnNeck;
			_tabletSpawnInstance.SetParent(_cameraModelTransform);
			_tabletSpawnInstance.ResetLocalPose();
			StartCoroutine(SwitchToNeckCameraModeAfterStart());
		}
	}

	private IEnumerator SwitchToNeckCameraModeAfterStart()
	{
		yield return null;
		yield return null;
		if (_cameraState == CameraState.CameraOnNeck)
		{
			SwitchToNeckCameraMode();
		}
	}

	private new void OnEnable()
	{
		base.OnEnable();
		InitCameraStrap();
		if (!_isInitialized)
		{
			_isInitialized = true;
			cameraState = CameraState.CameraDisabled;
		}
		cameraPosition = CameraPosition.CameraDefault;
		ZoneManagement.OnZoneChange += OnZoneChanged;
		if (_swapTablet != null && _swapEmobi != null && _dummyTablet != null)
		{
			LckGameObjectSwapCosmetic swapTablet = _swapTablet;
			swapTablet.OnCosmeticSpawned = (Action<GameObject>)Delegate.Combine(swapTablet.OnCosmeticSpawned, new Action<GameObject>(_dummyTablet.OnTabletCosmeticSpawned));
			LckGameObjectSwapCosmetic swapEmobi = _swapEmobi;
			swapEmobi.OnCosmeticSpawned = (Action<GameObject>)Delegate.Combine(swapEmobi.OnCosmeticSpawned, new Action<GameObject>(_dummyTablet.OnEmobiCosmeticSpawned));
		}
	}

	private void Update()
	{
		_tabletSpawnInstance.Update();
	}

	private new void OnDisable()
	{
		base.OnDisable();
		SetFoveationOverridden(isOverridden: false);
		ZoneManagement.OnZoneChange -= OnZoneChanged;
		if (_swapTablet != null && _swapEmobi != null && _dummyTablet != null)
		{
			LckGameObjectSwapCosmetic swapTablet = _swapTablet;
			swapTablet.OnCosmeticSpawned = (Action<GameObject>)Delegate.Remove(swapTablet.OnCosmeticSpawned, new Action<GameObject>(_dummyTablet.OnTabletCosmeticSpawned));
			LckGameObjectSwapCosmetic swapEmobi = _swapEmobi;
			swapEmobi.OnCosmeticSpawned = (Action<GameObject>)Delegate.Remove(swapEmobi.OnCosmeticSpawned, new Action<GameObject>(_dummyTablet.OnEmobiCosmeticSpawned));
		}
	}

	public override void Tick()
	{
		if (_followTransform != null && base.transform.parent != null)
		{
			Matrix4x4 localToWorldMatrix = base.transform.parent.localToWorldMatrix;
			Vector3 position = localToWorldMatrix.MultiplyPoint(_followTransform.localPosition + _followTransform.localRotation * new Vector3(0f, -0.05f, 0.1f));
			Quaternion rotation = Quaternion.LookRotation(localToWorldMatrix.MultiplyVector(_followTransform.localRotation * Vector3.forward), localToWorldMatrix.MultiplyVector(_followTransform.localRotation * Vector3.up));
			base.transform.SetPositionAndRotation(position, rotation);
		}
		if (_restoreToChestPending)
		{
			TryRestoreToChest();
		}
		switch (_cameraState)
		{
		case CameraState.CameraOnNeck:
			UpdateCameraStrap();
			if (_cameraModelGrabbable.isGrabbed)
			{
				GorillaGrabber grabber3 = _cameraModelGrabbable.grabber;
				Transform gorillaGrabberTransform2 = grabber3.transform;
				if (ShouldSpawnCamera(gorillaGrabberTransform2))
				{
					SpawnCamera(grabber3, gorillaGrabberTransform2);
				}
			}
			else
			{
				ResetCameraModel();
			}
			break;
		case CameraState.CameraSpawned:
		{
			UpdateCameraStrap();
			if (_cameraModelGrabbable.isGrabbed)
			{
				GorillaGrabber grabber = _cameraModelGrabbable.grabber;
				Transform gorillaGrabberTransform = grabber.transform;
				if (ShouldSpawnCamera(gorillaGrabberTransform))
				{
					SpawnCamera(grabber, gorillaGrabberTransform);
				}
			}
			else
			{
				ResetCameraModel();
			}
			if (!_tabletSpawnInstance.isSpawned)
			{
				break;
			}
			UpdatePreviewVisibility();
			Transform transform2;
			if (_tabletSpawnInstance.directGrabbable.isGrabbed)
			{
				_shouldMoveCameraToNeck = false;
				GorillaGrabber grabber2 = _tabletSpawnInstance.directGrabbable.grabber;
				Transform transform = grabber2.transform;
				if (!ShouldSpawnCamera(transform))
				{
					cameraState = CameraState.CameraOnNeck;
					_cameraModelGrabbable.target.SetPositionAndRotation(transform.position, transform.rotation * Quaternion.Euler(_chestSpawnRotationOffset.x, _chestSpawnRotationOffset.y, _chestSpawnRotationOffset.z));
					_tabletSpawnInstance.directGrabbable.ForceRelease();
					_tabletSpawnInstance.SetParent(_cameraModelTransform);
					_tabletSpawnInstance.ResetLocalPose();
					_cameraModelGrabbable.ForceGrab(grabber2);
					_cameraModelGrabbable.onReleased -= OnCameraModelReleased;
					_cameraModelGrabbable.onReleased += OnCameraModelReleased;
					SwitchToNeckCameraMode();
				}
			}
			else if (_shouldMoveCameraToNeck && Time.time > _moveCameraToNeckCheckEndTime)
			{
				_shouldMoveCameraToNeck = false;
			}
			else if (_shouldMoveCameraToNeck && GtTag.TryGetTransform(GtTagType.HMD, out transform2) && Vector3.SqrMagnitude(base.transform.position - tabletSpawnInstance.position) >= _snapToNeckDistance * _snapToNeckDistance)
			{
				cameraState = CameraState.CameraOnNeck;
				_tabletSpawnInstance.SetParent(_cameraModelTransform);
				_tabletSpawnInstance.ResetLocalPose();
				_shouldMoveCameraToNeck = false;
				SwitchToNeckCameraMode();
			}
			break;
		}
		}
		UpdateFoveationForHeadsetCapture();
		if (!IsSlingshotActiveInHierarchy())
		{
			cameraPosition = CameraPosition.CameraDefault;
		}
		else
		{
			cameraPosition = CameraPosition.CameraSlingshot;
		}
	}

	private void OnZoneChanged(ZoneData[] zones)
	{
		if (_tabletSpawnInstance.isSpawned && !_tabletSpawnInstance.directGrabbable.isGrabbed)
		{
			_shouldMoveCameraToNeck = true;
			_moveCameraToNeckCheckEndTime = Time.time + _snapToNeckCheckWindowSeconds;
		}
	}

	private void OnDestroy()
	{
		_tabletSpawnInstance.Dispose();
	}

	[ContextMenu("Put tablet on neck")]
	public void ManuallySetCameraOnNeck()
	{
		if (cameraState != CameraState.CameraOnNeck && cameraState != CameraState.CameraDisabled && _tabletSpawnInstance.isSpawned)
		{
			cameraState = CameraState.CameraOnNeck;
			_tabletSpawnInstance.SetParent(_cameraModelTransform);
			_tabletSpawnInstance.ResetLocalPose();
			_shouldMoveCameraToNeck = false;
			SwitchToNeckCameraMode();
		}
	}

	private void SwitchToNeckCameraMode()
	{
		GTLckController controller = _tabletSpawnInstance.Controller;
		if (controller != null && controller.CurrentCameraMode == CameraMode.Selfie)
		{
			_returnToCameraMode = CameraMode.Selfie;
			controller.SetCameraMode(CameraMode.FirstPerson);
		}
	}

	private void RestoreCameraModeAfterNeck()
	{
		if (_returnToCameraMode.HasValue)
		{
			GTLckController controller = _tabletSpawnInstance.Controller;
			if (controller != null && controller.CurrentCameraMode == CameraMode.FirstPerson)
			{
				controller.SetCameraMode(_returnToCameraMode.Value);
			}
			_returnToCameraMode = null;
		}
	}

	private void OnCameraModelReleased()
	{
		_cameraModelGrabbable.onReleased -= OnCameraModelReleased;
		ResetCameraModel();
	}

	public void SpawnCamera(GorillaGrabber overrideGorillaGrabber, Transform transform)
	{
		if (!_tabletSpawnInstance.isSpawned)
		{
			_tabletSpawnInstance.SpawnCamera();
		}
		cameraState = CameraState.CameraSpawned;
		RestoreCameraModeAfterNeck();
		_cameraModelGrabbable.ForceRelease();
		_tabletSpawnInstance.ResetParent();
		Vector3 vector = Vector3.zero;
		Vector3 zero = Vector3.zero;
		zero = _rotationOffsetWindows;
		switch (overrideGorillaGrabber.XrNode)
		{
		case XRNode.LeftHand:
			vector = _leftHandSpawnOffsetWindows;
			zero.z = 12f;
			break;
		case XRNode.RightHand:
			vector = _rightHandSpawnOffsetWindows;
			zero.z = -12f;
			break;
		}
		if (!GTPlayer.Instance.IsDefaultScale)
		{
			vector *= 0.06f;
		}
		vector = transform.rotation * vector;
		_tabletSpawnInstance.SetPositionAndRotation(transform.position + vector, transform.rotation * Quaternion.Euler(zero));
		_tabletSpawnInstance.directGrabbable.ForceGrab(overrideGorillaGrabber);
		_tabletSpawnInstance.SetLocalScale(Vector3.one);
	}

	private bool ShouldSpawnCamera(Transform gorillaGrabberTransform)
	{
		Matrix4x4 worldToLocalMatrix = transform.worldToLocalMatrix;
		Vector3 vector = worldToLocalMatrix.MultiplyPoint(_cameraModelOriginTransform.position);
		Vector3 vector2 = worldToLocalMatrix.MultiplyPoint(gorillaGrabberTransform.position);
		return Vector3.SqrMagnitude(vector - vector2) >= _activateDistance * _activateDistance;
	}

	private void ChangeCameraModelParent(Transform transform)
	{
		if (_cameraModelTransform != null)
		{
			_cameraModelGrabbable.SetOriginalTargetParent(transform);
			if (!_cameraModelGrabbable.isGrabbed)
			{
				_cameraModelTransform.transform.parent = transform;
				_cameraModelTransform.transform.localPosition = Vector3.zero;
			}
		}
	}

	private void InitCameraStrap()
	{
		_cameraStrapRenderer.positionCount = _cameraStrapPoints.Length;
		_cameraStrapPositions = new Vector3[_cameraStrapPoints.Length];
	}

	private void UpdateCameraStrap()
	{
		for (int i = 0; i < _cameraStrapPoints.Length; i++)
		{
			_cameraStrapPositions[i] = _cameraStrapPoints[i].position;
		}
		_cameraStrapRenderer.SetPositions(_cameraStrapPositions);
		Vector3 lossyScale = transform.lossyScale;
		float num = (lossyScale.x + lossyScale.y + lossyScale.z) * 0.3333333f;
		_cameraStrapRenderer.widthMultiplier = num * 0.02f;
		Color color = ((cameraState == CameraState.CameraSpawned) ? _ghostColor : _normalColor);
		_cameraStrapRenderer.startColor = color;
		_cameraStrapRenderer.endColor = color;
	}

	private void ResetCameraModel()
	{
		_cameraModelTransform.localPosition = Vector3.zero;
		_cameraModelTransform.localRotation = Quaternion.identity;
	}

	private VRRig GetLocalRig()
	{
		if (_localRig == null)
		{
			_localRig = VRRigCache.Instance.localRig.Rig;
		}
		return _localRig;
	}

	private bool IsSlingshotHeldInHand(out bool leftHand, out bool rightHand)
	{
		VRRig localRig = GetLocalRig();
		if (localRig == null)
		{
			leftHand = false;
			rightHand = false;
			return false;
		}
		leftHand = localRig.projectileWeapon.InLeftHand();
		rightHand = localRig.projectileWeapon.InRightHand();
		return localRig.projectileWeapon.InHand();
	}

	private bool IsSlingshotActiveInHierarchy()
	{
		VRRig localRig = GetLocalRig();
		if (localRig == null || localRig.projectileWeapon == null)
		{
			return false;
		}
		return localRig.projectileWeapon.gameObject.activeInHierarchy;
	}
}
