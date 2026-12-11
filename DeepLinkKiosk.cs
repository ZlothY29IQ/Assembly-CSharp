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

	private string MothershipResolvedVideoURL = string.Empty;

	private bool ready;

	private async void Start()
	{
		visual.SetActive(value: false);
		int tdCallsOut = 0;
		while (PlayFabTitleDataCache.Instance == null || GorillaComputer.instance == null || GorillaComputer.instance.GetServerTime().Year < 2000)
		{
			await Task.Delay(500);
		}
		tdCallsOut++;
		PlayFabTitleDataCache.Instance.GetTitleData(titleDataKey, delegate(string data)
		{
			try
			{
				settings = JsonConvert.DeserializeObject<DeepLinkKioskSettings>(data);
			}
			catch (Exception ex)
			{
				Debug.LogError("DeepLinkKiosk :: Start :: Couldn't read the " + titleDataKey + " title data: " + ex.Message);
			}
			finally
			{
				tdCallsOut--;
			}
		}, delegate(PlayFabError err)
		{
			Debug.Log($"DeepLinkKiosk :: Start :: TitleData Error {err}");
			tdCallsOut--;
		});
		if (settings.VideoURL.Length > 0)
		{
			tdCallsOut++;
			MothershipClientApiUnity.GetDLCFileDetails(settings.VideoURL, delegate(SharedDownloadableFileResult result)
			{
				MothershipResolvedVideoURL = result.url;
				tdCallsOut--;
			}, delegate(MothershipError error, int status)
			{
				Debug.Log("DeepLinkKiosk: FILE FETCH FAILED Mothership Error: " + error.MothershipErrorCode + " Trace ID: " + error.TraceId + " Message: " + error.Message);
				tdCallsOut--;
			});
		}
		while (tdCallsOut > 0)
		{
			await Task.Yield();
		}
		visual.SetActive(settings.ActiveOffOculus);
		if (!visual.activeInHierarchy)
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
		if (MothershipResolvedVideoURL.Length > 0)
		{
			videoPlayer.url = MothershipResolvedVideoURL;
			videoPlayer.Prepare();
		}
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
		if (ready && videoPlayer.isPlaying)
		{
			videoPlayer.Pause();
		}
	}

	protected override void OnBecameObservable()
	{
		if (ready && MothershipResolvedVideoURL.Length > 0)
		{
			videoPlayer.Play();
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
