using UnityEngine;

[AddComponentMenu("GorillaTag/Seasonal/Microphone Cosmetic")]
public class MicrophoneCosmetic : MonoBehaviour
{
	[SerializeField]
	[Tooltip("Optional. When unset, the local player's head (main camera) is used.")]
	private Transform mouthTransform;

	[SerializeField]
	private Vector2 mouthProximityRampRange = new Vector2(0.6f, 0.3f);

	private AudioSource audioSource;

	private float[] zero = new float[1];

	private TransferrableObject transferrableObject;

	private bool isLocalOwner;

	[OnEnterPlay_Set(false)]
	private static bool s_liveCaptureActive;

	public static void SetLiveCaptureActive(bool active)
	{
		s_liveCaptureActive = active;
	}

	private void Awake()
	{
		audioSource = GetComponent<AudioSource>();
		audioSource.loop = true;
		transferrableObject = GetComponentInParent<TransferrableObject>(includeInactive: true);
	}

	private bool IsLocallyOwned()
	{
		if (transferrableObject != null)
		{
			return transferrableObject.IsLocalObject();
		}
		VRRig componentInParent = GetComponentInParent<VRRig>();
		if (componentInParent != null)
		{
			return componentInParent.isOfflineVRRig;
		}
		return false;
	}

	private bool TryStartMicrophone()
	{
		if (audioSource.clip != null)
		{
			return true;
		}
		if (!Application.isEditor && Application.platform == RuntimePlatform.Android && Microphone.devices.Length != 0)
		{
			audioSource.clip = Microphone.Start(Microphone.devices[0], loop: true, 10, 16000);
		}
		else
		{
			int sampleRate = AudioSettings.GetConfiguration().sampleRate;
			audioSource.clip = Microphone.Start(null, loop: true, 10, sampleRate);
		}
		return audioSource.clip != null;
	}

	private void OnEnable()
	{
		isLocalOwner = IsLocallyOwned();
		if (!isLocalOwner || !TryStartMicrophone())
		{
			isLocalOwner = false;
			return;
		}
		if (mouthTransform == null && Camera.main != null)
		{
			mouthTransform = Camera.main.transform;
		}
		int num = ((Application.platform == RuntimePlatform.Android && Microphone.devices.Length != 0) ? Microphone.GetPosition(Microphone.devices[0]) : Microphone.GetPosition(null));
		num -= 10;
		if ((float)num < 0f)
		{
			num = audioSource.clip.samples + num - 1;
		}
		audioSource.GTPlay();
		audioSource.timeSamples = num;
	}

	private void OnDisable()
	{
		audioSource.GTStop();
	}

	private void Update()
	{
		if (isLocalOwner && !(mouthTransform == null))
		{
			Vector3 vector = mouthTransform.position - transform.position;
			float sqrMagnitude = vector.sqrMagnitude;
			float num = 0f;
			if (!s_liveCaptureActive && sqrMagnitude < mouthProximityRampRange.x * mouthProximityRampRange.x)
			{
				float magnitude = vector.magnitude;
				num = Mathf.InverseLerp(mouthProximityRampRange.x, mouthProximityRampRange.y, magnitude);
			}
			if (num != audioSource.volume)
			{
				audioSource.volume = num;
			}
			int num2 = (audioSource.timeSamples -= 10);
			if ((float)num2 < 0f)
			{
				num2 = audioSource.clip.samples + num2 - 1;
			}
			audioSource.clip.SetData(zero, num2);
		}
	}

	private void OnAudioFilterRead(float[] data, int channels)
	{
	}
}
