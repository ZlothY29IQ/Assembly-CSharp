using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PlayerNameText : MonoBehaviour, IBuildValidation
{
	private enum Mode
	{
		CosmeticOwner,
		LocalPlayer,
		NearestPlayer,
		NearestOtherPlayer,
		FurthestPlayer,
		FurthestOtherPlayer,
		RandomPlayer,
		RandomOtherPlayer
	}

	[SerializeField]
	private Mode mode;

	[SerializeField]
	private TMP_Text tmp_text;

	private int _seed;

	private bool _hasSeed;

	private void OnEnable()
	{
		if (_hasSeed)
		{
			FetchNameSeeded(_seed);
		}
		else
		{
			FetchName();
		}
	}

	public void FetchName()
	{
		FetchName(null);
	}

	public void FetchNameSeeded(int seed)
	{
		_seed = seed;
		_hasSeed = true;
		FetchName(new SRand(seed));
	}

	private void FetchName(SRand? seeded)
	{
		VRRig vRRig = null;
		List<VRRig> list = new List<VRRig>();
		switch (mode)
		{
		case Mode.CosmeticOwner:
			vRRig = GetComponentInParent<VRRig>();
			break;
		case Mode.LocalPlayer:
			vRRig = VRRig.LocalRig;
			break;
		case Mode.RandomPlayer:
			VRRigCache.Instance.GetActiveRigs(list);
			vRRig = PickRandom(list, seeded);
			break;
		case Mode.RandomOtherPlayer:
			VRRigCache.Instance.GetAllUsedRigs(list);
			vRRig = PickRandom(list, seeded);
			break;
		case Mode.NearestPlayer:
			VRRigCache.Instance.GetActiveRigs(list);
			vRRig = getNearest(list);
			break;
		case Mode.NearestOtherPlayer:
			VRRigCache.Instance.GetAllUsedRigs(list);
			vRRig = getNearest(list);
			break;
		case Mode.FurthestPlayer:
			VRRigCache.Instance.GetActiveRigs(list);
			vRRig = getFurthest(list);
			break;
		case Mode.FurthestOtherPlayer:
			VRRigCache.Instance.GetAllUsedRigs(list);
			vRRig = getFurthest(list);
			break;
		}
		tmp_text.text = ((vRRig != null) ? vRRig.playerNameVisible : "MONKE");
	}

	private static VRRig PickRandom(List<VRRig> rigs, SRand? seeded)
	{
		if (rigs.Count == 0)
		{
			return null;
		}
		if (seeded.HasValue)
		{
			SRand valueOrDefault = seeded.GetValueOrDefault();
			rigs.Sort(CompareByActorNumber);
			return rigs[valueOrDefault.NextInt(rigs.Count)];
		}
		return rigs[Random.Range(0, rigs.Count)];
	}

	private static int CompareByActorNumber(VRRig a, VRRig b)
	{
		int num = ((a.Creator != null) ? a.Creator.ActorNumber : int.MinValue);
		int value = ((b.Creator != null) ? b.Creator.ActorNumber : int.MinValue);
		return num.CompareTo(value);
	}

	private VRRig getNearest(List<VRRig> rigs)
	{
		VRRig result = null;
		float num = float.PositiveInfinity;
		for (int i = 0; i < rigs.Count; i++)
		{
			float num2 = Vector3.Distance(rigs[i].transform.position, base.transform.position);
			if (num2 < num)
			{
				result = rigs[i];
				num = num2;
			}
		}
		return result;
	}

	private VRRig getFurthest(List<VRRig> rigs)
	{
		VRRig result = null;
		float num = 0f;
		for (int i = 0; i < rigs.Count; i++)
		{
			float num2 = Vector3.Distance(rigs[i].transform.position, base.transform.position);
			if (num2 > num)
			{
				result = rigs[i];
				num = num2;
			}
		}
		return result;
	}

	bool IBuildValidation.BuildValidationCheck()
	{
		if (tmp_text == null)
		{
			Debug.Log("Hey Monke!! You gotta gimme a TMP_Text object!");
			return false;
		}
		return true;
	}
}
