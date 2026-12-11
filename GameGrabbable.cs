using System;
using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("GorillaTag/Game Entity/Game Grabbable")]
public class GameGrabbable : MonoBehaviour
{
	[Serializable]
	public class SnapGrabPoints
	{
		public bool isLeftHand;

		public Transform handTransform;

		[Tooltip("Snap to this point however the hand approaches, ignoring its distance and angle. For objects like balls that can be grabbed from any side.")]
		public bool anyApproach;
	}

	public GameEntity gameEntity;

	public List<SnapGrabPoints> snapGrabPoints;

	private static readonly Vector3 GRAB_UP = new Vector3(0f, 0f, 1f);

	private static readonly Vector3 GRAB_PALM = new Vector3(1f, 0f, 0f);

	private void Awake()
	{
	}

	public bool GetBestGrabPoint(Vector3 handPos, Quaternion handRot, int handIndex, out GameGrab grab)
	{
		float num = 0.15f;
		bool flag = false;
		grab = default(GameGrab);
		grab.position = base.transform.position;
		grab.rotation = base.transform.rotation;
		bool flag2 = GamePlayer.IsLeftHand(handIndex);
		if (this.snapGrabPoints != null)
		{
			for (int i = 0; i < this.snapGrabPoints.Count; i++)
			{
				SnapGrabPoints snapGrabPoints = this.snapGrabPoints[i];
				if (snapGrabPoints.isLeftHand == flag2 && snapGrabPoints.anyApproach)
				{
					grab.position = handPos + handRot * Quaternion.Inverse(snapGrabPoints.handTransform.localRotation) * -snapGrabPoints.handTransform.localPosition;
					grab.rotation = handRot * Quaternion.Inverse(snapGrabPoints.handTransform.localRotation);
					flag = true;
				}
				else if (snapGrabPoints.isLeftHand == flag2 && !(Vector3.Dot(snapGrabPoints.handTransform.rotation * GRAB_UP, handRot * GRAB_UP) < 0f) && !(Vector3.Dot(snapGrabPoints.handTransform.rotation * GRAB_PALM, handRot * GRAB_PALM) < 0f) && !((double)(handPos - snapGrabPoints.handTransform.position).sqrMagnitude > 0.0225))
				{
					grab.position = handPos + handRot * Quaternion.Inverse(snapGrabPoints.handTransform.localRotation) * -snapGrabPoints.handTransform.localPosition;
					grab.rotation = handRot * Quaternion.Inverse(snapGrabPoints.handTransform.localRotation);
					flag = true;
				}
			}
		}
		if (!flag)
		{
			return false;
		}
		Vector3 vector = grab.position - handPos;
		if (vector.sqrMagnitude > num * num)
		{
			grab.position = handPos + vector.normalized * num;
		}
		return true;
	}

	public bool TryGetHandLocalPose(bool isLeftHand, out Vector3 localPosition, out Quaternion localRotation)
	{
		if (snapGrabPoints != null)
		{
			foreach (SnapGrabPoints snapGrabPoint in snapGrabPoints)
			{
				if (snapGrabPoint != null && snapGrabPoint.isLeftHand == isLeftHand && !(snapGrabPoint.handTransform == null))
				{
					localRotation = Quaternion.Inverse(snapGrabPoint.handTransform.localRotation);
					localPosition = localRotation * -snapGrabPoint.handTransform.localPosition;
					return true;
				}
			}
		}
		localPosition = Vector3.zero;
		localRotation = Quaternion.identity;
		return false;
	}
}
