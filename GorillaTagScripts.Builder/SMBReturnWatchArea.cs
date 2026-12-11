using GorillaExtensions;
using GorillaLocomotion;
using UnityEngine;

namespace GorillaTagScripts.Builder;

public class SMBReturnWatchArea : MonoBehaviour
{
	[SerializeField]
	private Transform returnPoint;

	private static SMBReturnWatchArea current;

	public static bool IsWatchActive
	{
		get
		{
			if (current != null)
			{
				return IsInSharedBlocksZone();
			}
			return false;
		}
	}

	private void OnTriggerEnter(Collider other)
	{
		if (IsLocalHead(other))
		{
			current = this;
			VRRig.LocalRig.EnableVStumpReturnWatch(on: false);
		}
	}

	private void OnTriggerExit(Collider other)
	{
		if (IsLocalHead(other))
		{
			current = this;
			VRRig.LocalRig.EnableVStumpReturnWatch(IsInSharedBlocksZone());
		}
	}

	private void OnDisable()
	{
		if (!(current != this))
		{
			current = null;
			if (VRRig.LocalRig != null)
			{
				VRRig.LocalRig.EnableVStumpReturnWatch(on: false);
			}
		}
	}

	public static bool TryReturnToLobby()
	{
		if (!IsWatchActive || current.returnPoint.IsNull())
		{
			return false;
		}
		GTPlayer instance = GTPlayer.Instance;
		if (instance == null)
		{
			return false;
		}
		Transform transform = current.returnPoint;
		instance.TeleportTo(transform, matchDestinationRotation: true, maintainVelocity: false);
		Vector3 vector = transform.position - instance.mainCamera.transform.position;
		if (vector.sqrMagnitude > 0.0001f)
		{
			instance.TeleportTo(instance.transform.position + vector, instance.transform.rotation);
		}
		VRRig.LocalRig.EnableVStumpReturnWatch(on: false);
		return true;
	}

	private static bool IsLocalHead(Collider other)
	{
		if (GTPlayer.Instance != null)
		{
			return other == GTPlayer.Instance.headCollider;
		}
		return false;
	}

	private static bool IsInSharedBlocksZone()
	{
		if (!ZoneManagement.IsInZone(GTZone.monkeBlocksShared) && !ZoneManagement.IsInZone(GTZone.monkeBlocksFeaturedA))
		{
			return ZoneManagement.IsInZone(GTZone.monkeBlocksFeaturedB);
		}
		return true;
	}
}
