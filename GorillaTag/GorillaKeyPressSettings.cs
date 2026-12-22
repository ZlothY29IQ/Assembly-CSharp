using UnityEngine;

namespace GorillaTag;

[CreateAssetMenu(fileName = "GorillaKeyPressSettings", menuName = "ScriptableObjects/UI/GorillaKeyPressSettings", order = 0)]
public class GorillaKeyPressSettings : ScriptableObject
{
	[Tooltip("Ignore new presses until the hand that pressed the key leaves it, so resting a hand on a key or brushing past doesn't type twice")]
	public bool requireReleaseBeforeRepress = true;

	[Tooltip("Seconds after a hand press before the key can be pressed again (real time, so hitches can't skip it)")]
	public float pressCooldown = 0.1f;

	[Tooltip("Press cooldown for keys with Fast Repeat on, e.g. delete")]
	public float fastRepeatPressCooldown = 0.05f;

	[Tooltip("Seconds a hand has to stay out of the key before the next press counts, so a hand on the edge of the key flickering out and back in doesn't type twice")]
	public float releaseDebounce = 0.05f;

	[Tooltip("Local offset the key moves by while pressed, e.g. (0, -0.01, 0). Zero leaves the key where it is")]
	public Vector3 pressTravel = new Vector3(0f, -0.01f, 0f);

	[Tooltip("Seconds the key takes to move down or back up")]
	public float pressTravelTime = 0.0333f;
}
