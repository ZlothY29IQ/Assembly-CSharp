using System;
using System.Collections;
using System.Globalization;
using GorillaExtensions;
using GorillaTag;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public abstract class GorillaKeyButton<TBinding> : MonoBehaviour where TBinding : Enum
{
	private const int TapSoundIndex = 66;

	private const float TapSoundVolume = 0.1f;

	public string characterString;

	public TBinding Binding;

	public bool functionKey;

	public Renderer ButtonRenderer;

	public ButtonColorSettings ButtonColorSettings;

	public TextMeshPro ButtonText;

	[Tooltip("These GameObjects will be Activated/Deactivated when this button is Activated/Deactivated")]
	public GameObject[] linkedObjects;

	[Tooltip("Intended for use with GorillaKeyWrapper")]
	public UnityEvent<TBinding> OnKeyButtonPressed = new UnityEvent<TBinding>();

	[Header("Key Press")]
	[Tooltip("Optional\nCooldown, release and travel settings, shared between keys. Without it the key can be pressed again right away and doesn't move")]
	public GorillaKeyPressSettings PressSettings;

	[Tooltip("Use the press settings' fast repeat cooldown, for keys pressed many times in a row, e.g. delete")]
	public bool fastRepeat;

	public bool testClick;

	public bool repeatTestClick;

	public float repeatCooldown = 2f;

	protected MaterialPropertyBlock propBlock;

	private Coroutine pressColorRoutine;

	private Color? unpressedColorOverride;

	private Collider pressingCollider;

	private double lastHandPressTime = double.MinValue;

	private double lastReleaseTime = double.MinValue;

	private int lastHandPressFrame = -1;

	private Vector3 restLocalPosition;

	private Coroutine pressTravelRoutine;

	private float lastTestClick;

	private float PressedTime
	{
		get
		{
			if (!(ButtonColorSettings != null))
			{
				return 0f;
			}
			return ButtonColorSettings.PressedTime;
		}
	}

	private bool RequireReleaseBeforeRepress
	{
		get
		{
			if (PressSettings != null)
			{
				return PressSettings.requireReleaseBeforeRepress;
			}
			return false;
		}
	}

	private float PressCooldown
	{
		get
		{
			if (PressSettings == null)
			{
				return 0f;
			}
			if (!fastRepeat)
			{
				return PressSettings.pressCooldown;
			}
			return PressSettings.fastRepeatPressCooldown;
		}
	}

	private void Awake()
	{
		if (ButtonRenderer == null)
		{
			ButtonRenderer = GetComponent<Renderer>();
		}
		propBlock = new MaterialPropertyBlock();
		restLocalPosition = transform.localPosition;
	}

	private void OnEnable()
	{
		SetLinkedObjectsActive(active: true);
		OnEnableEvents();
	}

	private void OnDisable()
	{
		SetLinkedObjectsActive(active: false);
		pressingCollider = null;
		if (pressColorRoutine != null)
		{
			pressColorRoutine = null;
			SetButtonColor(pressed: false);
		}
		if (pressTravelRoutine != null)
		{
			pressTravelRoutine = null;
			transform.localPosition = restLocalPosition;
		}
		OnDisableEvents();
	}

	private void SetLinkedObjectsActive(bool active)
	{
		for (int i = 0; i < linkedObjects.Length; i++)
		{
			if (linkedObjects[i].IsNotNull())
			{
				linkedObjects[i].SetActive(active);
			}
		}
	}

	private void OnTriggerEnter(Collider collider)
	{
		GorillaTriggerColliderHandIndicator componentInParent = collider.GetComponentInParent<GorillaTriggerColliderHandIndicator>();
		if (!componentInParent || (RequireReleaseBeforeRepress && IsHeldDown()))
		{
			return;
		}
		double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
		if (Time.frameCount != lastHandPressFrame && !(realtimeSinceStartupAsDouble - lastHandPressTime < (double)PressCooldown))
		{
			if (RequireReleaseBeforeRepress && realtimeSinceStartupAsDouble - lastReleaseTime < (double)PressSettings.releaseDebounce)
			{
				pressingCollider = collider;
				return;
			}
			lastHandPressTime = realtimeSinceStartupAsDouble;
			lastHandPressFrame = Time.frameCount;
			pressingCollider = collider;
			PressButton(componentInParent.isLeftHand);
		}
	}

	private void OnTriggerExit(Collider collider)
	{
		if (collider == pressingCollider)
		{
			pressingCollider = null;
			lastReleaseTime = Time.realtimeSinceStartupAsDouble;
		}
	}

	private bool IsHeldDown()
	{
		if (pressingCollider != null && pressingCollider.enabled)
		{
			return pressingCollider.gameObject.activeInHierarchy;
		}
		return false;
	}

	public void Click(bool leftHand = false)
	{
		PressButton(leftHand);
	}

	private void PressButton(bool isLeftHand)
	{
		OnButtonPressedEvent();
		OnKeyButtonPressed?.Invoke(Binding);
		PressButtonColorUpdate();
		PressButtonTravel();
		GorillaTagger instance = GorillaTagger.Instance;
		instance.StartVibration(isLeftHand, instance.tapHapticStrength / 2f, instance.tapHapticDuration);
		instance.offlineVRRig.PlayHandTapLocal(66, isLeftHand, 0.1f);
		if (NetworkSystem.Instance.InRoom && instance.myVRRig != null)
		{
			instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.Others, 66, isLeftHand, 0.1f);
		}
	}

	protected abstract void OnButtonPressedEvent();

	protected virtual void OnEnableEvents()
	{
	}

	protected virtual void OnDisableEvents()
	{
	}

	public virtual void PressButtonColorUpdate()
	{
		if (gameObject.activeInHierarchy && !(ButtonRenderer == null) && !(ButtonColorSettings == null))
		{
			if (pressColorRoutine != null)
			{
				StopCoroutine(pressColorRoutine);
			}
			SetButtonColor(pressed: true);
			pressColorRoutine = StartCoroutine(PressColorRoutine());
		}
	}

	private IEnumerator PressColorRoutine()
	{
		yield return new WaitForSeconds(PressedTime);
		SetButtonColor(pressed: false);
		pressColorRoutine = null;
	}

	protected void SetUnpressedColorOverride(Color? color)
	{
		if (!(unpressedColorOverride == color))
		{
			unpressedColorOverride = color;
			if (pressColorRoutine == null)
			{
				SetButtonColor(pressed: false);
			}
		}
	}

	public void SetColorHex(string color)
	{
		SetUnpressedColorOverride(new Color((float)int.Parse(color.Substring(0, 2), NumberStyles.HexNumber) / 255f, (float)int.Parse(color.Substring(2, 2), NumberStyles.HexNumber) / 255f, (float)int.Parse(color.Substring(4, 2), NumberStyles.HexNumber) / 255f));
	}

	public void UnsetColor()
	{
		unpressedColorOverride = null;
		if (pressColorRoutine == null)
		{
			SetButtonColor(pressed: false);
		}
	}

	private void SetButtonColor(bool pressed)
	{
		if (ButtonRenderer == null)
		{
			return;
		}
		Color value;
		if (pressed)
		{
			if (ButtonColorSettings == null)
			{
				return;
			}
			value = ButtonColorSettings.PressedColor;
		}
		else if (unpressedColorOverride.HasValue)
		{
			value = unpressedColorOverride.Value;
		}
		else
		{
			if (!(ButtonColorSettings != null))
			{
				propBlock.Clear();
				ButtonRenderer.SetPropertyBlock(propBlock);
				return;
			}
			value = ButtonColorSettings.UnpressedColor;
		}
		propBlock.SetColor(ShaderProps._BaseColor, value);
		propBlock.SetColor(ShaderProps._Color, value);
		ButtonRenderer.SetPropertyBlock(propBlock);
	}

	private void PressButtonTravel()
	{
		if (!(PressSettings == null) && !(PressSettings.pressTravel == Vector3.zero) && gameObject.activeInHierarchy)
		{
			if (pressTravelRoutine != null)
			{
				StopCoroutine(pressTravelRoutine);
			}
			pressTravelRoutine = StartCoroutine(PressTravelRoutine());
		}
	}

	private IEnumerator PressTravelRoutine()
	{
		Vector3 pressedLocalPosition = restLocalPosition + PressSettings.pressTravel;
		yield return MoveKey(transform.localPosition, pressedLocalPosition);
		float releaseTime = Time.time + PressedTime;
		while (Time.time < releaseTime || IsHeldDown())
		{
			yield return null;
		}
		yield return MoveKey(pressedLocalPosition, restLocalPosition);
		pressTravelRoutine = null;
	}

	private IEnumerator MoveKey(Vector3 from, Vector3 to)
	{
		float duration = Mathf.Max(0.001f, PressSettings.pressTravelTime);
		for (float t = 0f; t < duration; t += Time.deltaTime)
		{
			transform.localPosition = Vector3.Lerp(from, to, t / duration);
			yield return null;
		}
		transform.localPosition = to;
	}
}
