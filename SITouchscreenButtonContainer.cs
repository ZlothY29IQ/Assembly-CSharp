using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("GorillaTag/Super Infection/SI Touchscreen Button Container")]
public class SITouchscreenButtonContainer : MonoBehaviour
{
	public SITouchscreenButton.SITouchscreenButtonType type;

	public string buttonTextString;

	public int data;

	public RectTransform backGround;

	public RectTransform backgroundShadow;

	public Image foreGround;

	public TextMeshProUGUI buttonText;

	public ITouchScreenStation station;

	[Header("Toggle Visual Settings")]
	public Color toggleOnColor = new Color(0f, 1f, 0.345098f);

	public Color toggleOffColor = new Color(0.5f, 0.5f, 0.5f);

	[Header("Toggle Text Settings")]
	[Tooltip("Text to display when toggle is ON")]
	public string toggleOnText = "ON";

	[Tooltip("Text to display when toggle is OFF")]
	public string toggleOffText = "OFF";

	public SITouchscreenButton button;

	[Tooltip("Extra width added to the left of the text, e.g. to make room for an icon")]
	[SerializeField]
	private float leftPadding;

	[SerializeField]
	[HideInInspector]
	private float _appliedTextShift;

	[SerializeField]
	private bool autoConfigure = true;

	[NonSerialized]
	private Color _cachedForegroundColor = new Color(-1f, -1f, -1f);

	public bool isUsable { get; private set; }

	private void Start()
	{
		if (Application.isPlaying && button != null && button.buttonMode == SITouchscreenButton.ButtonMode.Toggle)
		{
			button.buttonToggled.AddListener(OnToggleStateChanged);
			UpdateToggleVisual(button.IsToggledOn);
		}
	}

	private void OnToggleStateChanged(SITouchscreenButton.SITouchscreenButtonType type, int data, int actorNr, bool isToggledOn)
	{
		UpdateToggleVisual(isToggledOn);
	}

	public void UpdateToggleVisual()
	{
		UpdateToggleVisual(button.IsToggledOn);
	}

	private void UpdateToggleVisual(bool isToggledOn)
	{
		if (_cachedForegroundColor.r < 0f)
		{
			_cachedForegroundColor = foreGround.color;
		}
		foreGround.color = (isToggledOn ? toggleOnColor : toggleOffColor);
		buttonText.text = (isToggledOn ? toggleOnText : toggleOffText);
	}

	public void SetUsable(bool newIsUsable)
	{
		if (_cachedForegroundColor.r < 0f)
		{
			_cachedForegroundColor = foreGround.color;
		}
		isUsable = newIsUsable;
		if (button.buttonMode == SITouchscreenButton.ButtonMode.Normal)
		{
			foreGround.color = (newIsUsable ? _cachedForegroundColor : Color.gray);
		}
		button.isUsable = newIsUsable;
	}

	public void ResetButtonSizing()
	{
		float num = (float)buttonTextString.Length * 0.0325f + leftPadding;
		float x = num + 0.014f;
		float x2 = buttonText.rectTransform.localScale.x;
		float x3 = (float)buttonTextString.Length * 4.05f + ((x2 > 0f) ? (leftPadding / x2) : 0f);
		foreGround.rectTransform.sizeDelta = new Vector2(num, 0.04f);
		backGround.sizeDelta = new Vector2(x, 0.053f);
		backgroundShadow.sizeDelta = backGround.sizeDelta;
		button.transform.localScale = new Vector3(x3, button.transform.localScale.y, button.transform.localScale.z);
		float num2 = leftPadding * 0.5f;
		float num3 = num2 - _appliedTextShift;
		if (!Mathf.Approximately(num3, 0f))
		{
			buttonText.rectTransform.anchoredPosition += new Vector2(num3, 0f);
			if (x2 > 0f)
			{
				button.transform.localPosition -= new Vector3(num3 / x2, 0f, 0f);
			}
			_appliedTextShift = num2;
		}
	}

	public void UpdateText(string newText, float padding = 0f)
	{
		buttonTextString = newText;
		buttonText.text = newText;
		leftPadding = padding;
		ResetButtonSizing();
	}
}
