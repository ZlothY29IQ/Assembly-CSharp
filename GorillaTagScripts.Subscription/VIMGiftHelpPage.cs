using System;
using TMPro;
using UnityEngine;

namespace GorillaTagScripts.Subscription;

public class VIMGiftHelpPage : MonoBehaviour
{
	private const string HelpText = "<b>GIFT SUBS</b>\nBuy Fan Club subs for the other players in your room. You have to be in a room to gift.\n\nEach gift goes to a player in the room who can receive one. Gifts left over stay in the room for players who join later.\n\n<b>CELEBRATIONS</b>\nVisible: everyone sees your gifts, and you sparkle for 5 minutes.\nHidden: nobody sees who gifted.";

	[SerializeField]
	[TextArea]
	private string _helpTextFooter;

	[SerializeField]
	private GameObject _mainPage;

	[SerializeField]
	private GameObject _helpPage;

	[SerializeField]
	private TMP_Text _helpText;

	[SerializeField]
	private SITouchscreenButtonContainer _infoButton;

	[SerializeField]
	private SITouchscreenButtonContainer _backButton;

	public event Action<bool> PageChanged;

	private void Awake()
	{
		_helpText.text = (string.IsNullOrEmpty(_helpTextFooter) ? "<b>GIFT SUBS</b>\nBuy Fan Club subs for the other players in your room. You have to be in a room to gift.\n\nEach gift goes to a player in the room who can receive one. Gifts left over stay in the room for players who join later.\n\n<b>CELEBRATIONS</b>\nVisible: everyone sees your gifts, and you sparkle for 5 minutes.\nHidden: nobody sees who gifted." : ("<b>GIFT SUBS</b>\nBuy Fan Club subs for the other players in your room. You have to be in a room to gift.\n\nEach gift goes to a player in the room who can receive one. Gifts left over stay in the room for players who join later.\n\n<b>CELEBRATIONS</b>\nVisible: everyone sees your gifts, and you sparkle for 5 minutes.\nHidden: nobody sees who gifted.\n" + _helpTextFooter));
	}

	private void OnEnable()
	{
		_infoButton.button.buttonPressed.AddListener(OnInfoPressed);
		_backButton.button.buttonPressed.AddListener(OnBackPressed);
		ShowHelp(show: false);
	}

	private void OnDisable()
	{
		_infoButton.button.buttonPressed.RemoveListener(OnInfoPressed);
		_backButton.button.buttonPressed.RemoveListener(OnBackPressed);
	}

	private void ShowHelp(bool show)
	{
		_mainPage.SetActive(!show);
		_helpPage.SetActive(show);
		this.PageChanged?.Invoke(show);
	}

	private void OnInfoPressed(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr)
	{
		ShowHelp(show: true);
	}

	private void OnBackPressed(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr)
	{
		ShowHelp(show: false);
	}
}
