using System;
using System.Threading.Tasks;
using GorillaNetworking;
using Newtonsoft.Json;
using PlayFab;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

public class DeepLinkKiosk : ObservableBehavior
{
	[Serializable]
	private class DeepLinkKioskSettings
	{
		public bool ActiveOculus;

		public bool ActiveOffOculus;

		public string DisplayName = "ORION DRIFT";

		public string VideoURL = "09cf693c-f55f-42d5-ac56-e11a964c0e68";

		[TextArea(6, 6)]
		public string LaunchWarning;

		[TextArea(6, 6)]
		public string NonLaunchWarning;

		public string LinkAppID = "7181769438517329";

		public string LinkPayload;
	}

	[SerializeField]
	private string titleDataKey;

	[SerializeField]
	private DeepLinkKioskSettings settings;

	[SerializeField]
	private GameObject visual;

	[SerializeField]
	private GameObject popUpButtons;

	[SerializeField]
	private TMP_Text[] displayName;

	[SerializeField]
	private TMP_Text popUp;

	[SerializeField]
	private Renderer[] screens;

	[SerializeField]
	private VideoPlayer videoPlayer;

	[SerializeField]
	private Material videoPlayerTargetMaterial;

	private static VideoPlayer _VideoPlayer;

	private string MothershipResolvedVideoURL = string.Empty;

	private bool ready;

	private int tdCallsOut;

	private void Awake()
	{
		if (!(videoPlayer == null))
		{
			if (_VideoPlayer == null)
			{
				_VideoPlayer = videoPlayer;
				_VideoPlayer.name = "DeepLinkKiosk_VideoPlayer";
				_VideoPlayer.transform.parent = null;
			}
			else
			{
				videoPlayer.gameObject.Destroy();
				videoPlayer = _VideoPlayer;
			}
		}
	}

	private async void Start()
	{
		visual.SetActive(value: false);
		while (PlayFabTitleDataCache.Instance == null || GorillaComputer.instance == null || GorillaComputer.instance.GetServerTime().Year < 2000)
		{
			await Task.Delay(500);
		}
		tdCallsOut++;
		PlayFabTitleDataCache.Instance.GetTitleData(titleDataKey, (string data) =>
		{
			try
			{
				settings = JsonConvert.DeserializeObject<DeepLinkKioskSettings>(data);
			}
			catch (Exception ex)
			{
				Debug.LogError("DeepLinkKiosk :: Start :: Couldn't read the " + titleDataKey + " title data: " + ex.Message);
				settings.ActiveOculus = false;
				settings.ActiveOffOculus = false;
			}
			finally
			{
				tdCallsOut--;
			}
		}, (PlayFabError err) =>
		{
			Debug.Log($"DeepLinkKiosk :: Start :: TitleData Error {err}");
			settings.ActiveOculus = false;
			settings.ActiveOffOculus = false;
			tdCallsOut--;
		});
		while (tdCallsOut > 0)
		{
			await Task.Yield();
		}
		if (settings.VideoURL.Length > 0)
		{
			tdCallsOut++;
			MothershipClientApiUnity.GetDLCFileDetails(settings.VideoURL, (SharedDownloadableFileResult result) =>
			{
				MothershipResolvedVideoURL = result.url;
				tdCallsOut--;
			}, (MothershipError error, int status) =>
			{
				Debug.Log("DeepLinkKiosk: FILE FETCH FAILED Mothership Error: " + error.MothershipErrorCode + " Trace ID: " + error.TraceId + " Message: " + error.Message);
				MothershipResolvedVideoURL = string.Empty;
				tdCallsOut--;
			});
		}
		while (tdCallsOut > 0)
		{
			await Task.Yield();
		}
		bool activeOffOculus = settings.ActiveOffOculus;
		visual.SetActive(activeOffOculus);
		if (!activeOffOculus)
		{
			return;
		}
		if (settings.DisplayName.Length > 0)
		{
			for (int num = 0; num < displayName.Length; num++)
			{
				displayName[num].text = settings.DisplayName;
			}
		}
		popUp.text = settings.NonLaunchWarning;
		popUpButtons.SetActive(popUp.text == settings.LaunchWarning);
		ready = true;
		if (observable)
		{
			OnBecameObservable();
		}
	}

	public void LaunchLinkedApp()
	{
	}

	private void OnDeepLinkSent(string obj)
	{
		Debug.Log("DeepLinkKiosk :: OnDeepLinkSent :: " + obj);
	}

	protected override void OnLostObservable()
	{
		if (ready && _VideoPlayer.isPlaying)
		{
			_VideoPlayer.Pause();
		}
	}

	protected override void OnBecameObservable()
	{
		if (ready && MothershipResolvedVideoURL.Length > 0)
		{
			if (_VideoPlayer.url != MothershipResolvedVideoURL)
			{
				_VideoPlayer.url = MothershipResolvedVideoURL;
			}
			_VideoPlayer.targetTexture = (RenderTexture)videoPlayerTargetMaterial.mainTexture;
			_VideoPlayer.Play();
			for (int i = 0; i < screens.Length; i++)
			{
				screens[i].material = videoPlayerTargetMaterial;
			}
		}
	}

	protected override void ObservableSliceUpdate()
	{
	}
}
