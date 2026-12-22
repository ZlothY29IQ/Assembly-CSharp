using Liv.Lck;
using Liv.Lck.GorillaTag;
using Unity.Cinemachine;
using UnityEngine;

public class MonitorOutputController : MonoBehaviour
{
	[SerializeField]
	private GTLckController _gtLckController;

	[Header("Desktop view")]
	[Tooltip("While recording, streaming or using Echo, show the captured image in the game window instead of rendering the scene a second time.")]
	[SerializeField]
	private bool _reuseCapture = true;

	[Tooltip("The scene is rendered for the window as usual if the captured image would be enlarged more than this. 1.35 lets a 1080p capture fill a 1440p window.")]
	[SerializeField]
	private float _maxCaptureUpscale = 1.35f;

	private const float CaptureWarmupSeconds = 0.25f;

	private Camera _lckCamera;

	private CameraMode _lckActiveCameraMode;

	private Camera _shoulderCamera;

	private float _shoulderCameraFov;

	private readonly LckDesktopOutput _desktopOutput = new LckDesktopOutput();

	private bool _hasShoulderCamera;

	private bool _isDesktopOutputRegistered;

	private bool _isShowingCapture;

	private float _captureReadyTime;

	private void Awake()
	{
		_lckCamera = _gtLckController.GetActiveCamera();
	}

	private void OnEnable()
	{
		_gtLckController.OnCameraModeChanged += OnCameraModeChanged;
		LckBodyCameraSpawner.OnCameraStateChange += CameraStateChanged;
	}

	private void Update()
	{
		if (Application.platform == RuntimePlatform.Android)
		{
			Object.Destroy(this);
			return;
		}
		if (_shoulderCamera == null)
		{
			StopShowingCapture();
			FindShoulderCamera();
			if (_shoulderCamera == null)
			{
				return;
			}
		}
		if (_lckCamera != null)
		{
			_shoulderCamera.transform.position = _lckCamera.transform.position;
			_shoulderCamera.transform.rotation = _lckCamera.transform.rotation;
			_shoulderCamera.fieldOfView = _lckCamera.fieldOfView;
		}
		else
		{
			_lckCamera = _gtLckController.GetActiveCamera();
		}
		SetShowingCapture(CanShowCapture());
	}

	private bool CanShowCapture()
	{
		LckService lckService = ((_reuseCapture && _hasShoulderCamera) ? LckService.GetService().Result : null);
		if (lckService == null || !lckService.IsCapturing().Result)
		{
			SetDesktopOutputRegistered(isRegistered: false);
			return false;
		}
		if (!_isDesktopOutputRegistered)
		{
			SetDesktopOutputRegistered(isRegistered: true);
			_captureReadyTime = Time.unscaledTime + 0.25f;
		}
		RenderTexture source = _desktopOutput.Source;
		if (source == null || Time.unscaledTime < _captureReadyTime)
		{
			return false;
		}
		if (_gtLckController.CurrentCameraMode == CameraMode.Headset)
		{
			return false;
		}
		if (PrivateUIRoom.GetInOverlay() || GorillaPropHuntGameManager.IsDesktopViewBlindfolded)
		{
			return false;
		}
		int pixelWidth = _shoulderCamera.pixelWidth;
		int pixelHeight = _shoulderCamera.pixelHeight;
		if ((float)pixelHeight <= (float)source.height * _maxCaptureUpscale)
		{
			return (float)(pixelWidth * source.height) <= (float)(pixelHeight * source.width) * 1.01f;
		}
		return false;
	}

	private void SetDesktopOutputRegistered(bool isRegistered)
	{
		if (_isDesktopOutputRegistered != isRegistered)
		{
			_isDesktopOutputRegistered = isRegistered;
			if (isRegistered)
			{
				LckMediator.RegisterMonitor(_desktopOutput);
				return;
			}
			LckMediator.UnregisterMonitor(_desktopOutput);
			_desktopOutput.SetRenderTexture(null);
		}
	}

	private void SetShowingCapture(bool isShowing)
	{
		if (isShowing)
		{
			_desktopOutput.Show(_shoulderCamera);
		}
		else if (_isShowingCapture)
		{
			_desktopOutput.Hide();
		}
		if (_isShowingCapture != isShowing)
		{
			_isShowingCapture = isShowing;
			if (_shoulderCamera != null)
			{
				_shoulderCamera.enabled = !isShowing;
			}
		}
	}

	private void StopShowingCapture()
	{
		SetShowingCapture(isShowing: false);
		SetDesktopOutputRegistered(isRegistered: false);
	}

	private void CameraStateChanged(LckBodyCameraSpawner.CameraState state)
	{
		switch (state)
		{
		case LckBodyCameraSpawner.CameraState.CameraDisabled:
			RestoreShoulderCamera();
			break;
		case LckBodyCameraSpawner.CameraState.CameraOnNeck:
			TakeOverShoulderCamera();
			break;
		case LckBodyCameraSpawner.CameraState.CameraSpawned:
			TakeOverShoulderCamera();
			break;
		}
	}

	private void OnDisable()
	{
		_gtLckController.OnCameraModeChanged -= OnCameraModeChanged;
		LckBodyCameraSpawner.OnCameraStateChange -= CameraStateChanged;
		StopShowingCapture();
		_hasShoulderCamera = false;
		if (_shoulderCamera != null)
		{
			_shoulderCamera.gameObject.GetComponentInChildren<CinemachineBrain>().enabled = true;
		}
	}

	private void OnDestroy()
	{
		_desktopOutput.Dispose();
	}

	private void OnCameraModeChanged(CameraMode mode, ILckCamera lckCamera)
	{
		_lckCamera = lckCamera.GetCameraComponent();
		_lckActiveCameraMode = mode;
	}

	private void TakeOverShoulderCamera()
	{
		FindShoulderCamera();
		if (!(_shoulderCamera == null))
		{
			_shoulderCamera.gameObject.GetComponentInChildren<CinemachineBrain>().enabled = false;
			_shoulderCamera.cullingMask &= ~(1 << LayerMask.NameToLayer("LCKHide"));
			_hasShoulderCamera = true;
		}
	}

	private void RestoreShoulderCamera()
	{
		StopShowingCapture();
		_hasShoulderCamera = false;
		FindShoulderCamera();
		if (!(_shoulderCamera == null))
		{
			_shoulderCamera.gameObject.GetComponentInChildren<CinemachineBrain>().enabled = true;
			_shoulderCamera.cullingMask |= 1 << LayerMask.NameToLayer("LCKHide");
			_shoulderCamera.fieldOfView = _shoulderCameraFov;
		}
	}

	private void FindShoulderCamera()
	{
		if (!(_shoulderCamera != null) && GorillaTagger.hasInstance && isActiveAndEnabled)
		{
			_shoulderCamera = GorillaTagger.Instance.thirdPersonCamera.GetComponentInChildren<Camera>();
			if (!(_shoulderCamera == null))
			{
				_shoulderCameraFov = _shoulderCamera.fieldOfView;
			}
		}
	}
}
