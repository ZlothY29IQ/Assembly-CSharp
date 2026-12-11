using System.Collections;
using TMPro;
using UnityEngine;

namespace GorillaTagScripts.Builder;

public class SMBFeaturedPlaque : MonoBehaviour
{
	[SerializeField]
	private SMBFeaturedMaps.FeaturedSlot featuredSlot;

	[SerializeField]
	private TMP_Text makerNameText;

	private Coroutine waitForLoginRoutine;

	private bool requestInProgress;

	private bool hasMakerName;

	private void OnEnable()
	{
		if (!hasMakerName && !requestInProgress)
		{
			ShowMakerName(null);
			waitForLoginRoutine = StartCoroutine(WaitForLoginThenRequest());
		}
	}

	private void OnDisable()
	{
		if (waitForLoginRoutine != null)
		{
			StopCoroutine(waitForLoginRoutine);
			waitForLoginRoutine = null;
		}
	}

	private IEnumerator WaitForLoginThenRequest()
	{
		WaitForSeconds wait = new WaitForSeconds(1f);
		while (SharedBlocksManager.instance == null || !MothershipClientContext.IsClientLoggedIn())
		{
			yield return wait;
		}
		waitForLoginRoutine = null;
		requestInProgress = true;
		SMBFeaturedMaps.RequestFeaturedMapId(featuredSlot, OnFeaturedMapIdResolved);
	}

	private void OnFeaturedMapIdResolved(string mapID)
	{
		if (!(this == null))
		{
			if (mapID.IsNullOrEmpty())
			{
				requestInProgress = false;
			}
			else
			{
				SharedBlocksManager.instance.RequestMapDataFromID(mapID, OnMapResolved);
			}
		}
	}

	private void OnMapResolved(SharedBlocksManager.SharedBlocksMap map)
	{
		if (!(this == null))
		{
			requestInProgress = false;
			ShowMakerName(map?.CreatorNickName);
		}
	}

	private void ShowMakerName(string makerName)
	{
		hasMakerName = !makerName.IsNullOrEmpty();
		if (makerNameText != null)
		{
			makerNameText.text = (hasMakerName ? ("By " + makerName) : string.Empty);
		}
	}
}
