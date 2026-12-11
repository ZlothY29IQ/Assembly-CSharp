using GorillaExtensions;
using UnityEngine;

[AddComponentMenu("GorillaTag/Environment/Second Look Skeleton Enabler")]
public class SecondLookSkeletonEnabler : Tappable
{
	public bool isTapped;

	public AudioSource playOnDisappear;

	public ParticleSystem particles;

	public GameObject spookyText;

	private SecondLookSkeleton skele;

	private bool disablingFromTap;

	private void Awake()
	{
		isTapped = false;
		skele = Object.FindFirstObjectByType<SecondLookSkeleton>();
		skele.spookyText = spookyText;
	}

	protected void OnDestroy()
	{
		if (!disablingFromTap)
		{
			isTapped = false;
			if (skele.IsNotNull())
			{
				skele.tapped = false;
			}
		}
	}

	public override void OnTapLocal(float tapStrength, float tapTime, PhotonMessageInfoWrapped info)
	{
		if (!isTapped)
		{
			base.OnTapLocal(tapStrength, tapTime, info);
			if (skele != null)
			{
				skele.tapped = true;
			}
			isTapped = true;
			disablingFromTap = true;
			base.gameObject.SetActive(value: false);
			disablingFromTap = false;
			playOnDisappear.GTPlay();
			particles.Play();
		}
	}
}
