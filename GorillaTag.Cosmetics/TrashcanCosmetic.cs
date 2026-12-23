using UnityEngine;
using UnityEngine.Events;

namespace GorillaTag.Cosmetics;

public class TrashcanCosmetic : MonoBehaviour
{
	public float minScoringDistance = 2f;

	[Min(0f)]
	[Tooltip("Minimum seconds between OnScored events, so spammed projectiles can't stack sounds and effects. Projectiles are still caught during the cooldown. 0 = no limit.")]
	[SerializeField]
	private float scoreCooldownSeconds;

	[Tooltip("(Optional) Use this target's cooldown timer instead of our own. Point several zones of one cosmetic at the same target so they share a cooldown.")]
	[SerializeField]
	private TrashcanCosmetic sharedCooldownSource;

	public UnityEvent OnScored;

	private float nextScoreTime;

	public void OnBasket(bool isLeftHand, Collider other)
	{
		if (other.TryGetComponent<SlingshotProjectile>(out var component) && component.GetDistanceTraveled() >= minScoringDistance)
		{
			if (TryStartScoreCooldown())
			{
				OnScored?.Invoke();
			}
			component.DestroyAfterRelease();
		}
	}

	private bool TryStartScoreCooldown()
	{
		if (scoreCooldownSeconds <= 0f)
		{
			return true;
		}
		TrashcanCosmetic trashcanCosmetic = ((sharedCooldownSource != null) ? sharedCooldownSource : this);
		if (Time.time < trashcanCosmetic.nextScoreTime)
		{
			return false;
		}
		trashcanCosmetic.nextScoreTime = Time.time + scoreCooldownSeconds;
		return true;
	}
}
