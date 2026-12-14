using System;
using System.Collections.Generic;
using Oculus.Platform;
using Oculus.Platform.Models;
using Steamworks;
using UnityEngine;

namespace GorillaTagScripts.Subscription;

public class VIMGiftWatch : MonoBehaviour
{
	[Serializable]
	private struct SteamOffer
	{
		public string offerIdLive;

		public string offerIdDev;

		public int displayIndexLive;

		public int displayIndexDev;

		public string price;
	}

	private const string PurchaseButtonsFoldoutGroup = "Purchase Buttons";

	private const string SteamOffersFoldoutGroup = "Steam Offers";

	private const string UnknownPrice = "$--.--";

	[SerializeField]
	private GameObject _foldout;

	[SerializeField]
	private VIMGiftHelpPage _helpPage;

	[SerializeField]
	private SITouchscreenButtonContainer _exitButton;

	[SerializeField]
	private SITouchscreenButtonContainer _buyOneButton;

	[SerializeField]
	private SITouchscreenButtonContainer _buyFiveButton;

	[SerializeField]
	private SITouchscreenButtonContainer _buyTenButton;

	[SerializeField]
	private GameObject _notInRoomText;

	[SerializeField]
	private float _iconPadding = 0.045f;

	[SerializeField]
	private string _steamOfferDisplayIdLive;

	[SerializeField]
	private string _steamOfferDisplayIdDev;

	[SerializeField]
	private SteamOffer _steamOneOffer;

	[SerializeField]
	private SteamOffer _steamFiveOffer;

	[SerializeField]
	private SteamOffer _steamTenOffer;

	[OnEnterPlay_Set(false)]
	private static bool processingGiftPurchase;

	private bool _foldoutEnabled;

	private bool _purchaseInFlight;

	private readonly Dictionary<string, string> _metaPrices = new Dictionary<string, string>();

	private Callback<MicroTxnAuthorizationResponse_t> _steamPurchaseAuthorized;

	public static bool ProcessingGiftPurchase => processingGiftPurchase;

	public static void Toggle(bool on)
	{
		VIMGiftSubManager.ShowWatch(on);
	}

	private void OnEnable()
	{
		_foldoutEnabled = false;
		if (_foldout != null)
		{
			_foldout.SetActive(value: false);
		}
		RoomSystem.JoinedRoomEvent += new Action(UpdatePurchaseButtons);
		RoomSystem.LeftRoomEvent += new Action(UpdatePurchaseButtons);
		_helpPage.PageChanged += OnHelpPageChanged;
		_exitButton.button.buttonPressed.AddListener(OnExitPressed);
	}

	private void OnDisable()
	{
		RoomSystem.JoinedRoomEvent -= new Action(UpdatePurchaseButtons);
		RoomSystem.LeftRoomEvent -= new Action(UpdatePurchaseButtons);
		_helpPage.PageChanged -= OnHelpPageChanged;
		_exitButton.button.buttonPressed.RemoveListener(OnExitPressed);
	}

	public void ToggleFoldout()
	{
		if (!(_foldout == null))
		{
			_foldoutEnabled = !_foldoutEnabled;
			_foldout.SetActive(_foldoutEnabled);
			if (_foldoutEnabled)
			{
				UpdatePriceLabels();
				UpdatePurchaseButtons();
			}
		}
	}

	private void OnExitPressed(SITouchscreenButton.SITouchscreenButtonType buttonType, int data, int actorNr)
	{
		CloseFoldout();
	}

	public void CloseFoldout()
	{
		if (_foldoutEnabled)
		{
			ToggleFoldout();
		}
	}

	private void OnHelpPageChanged(bool showingHelp)
	{
		if (!showingHelp)
		{
			UpdatePurchaseButtons();
		}
	}

	private void UpdatePurchaseButtons()
	{
		bool inRoom = NetworkSystem.Instance.InRoom;
		_buyOneButton.gameObject.SetActive(inRoom);
		_buyFiveButton.gameObject.SetActive(inRoom);
		_buyTenButton.gameObject.SetActive(inRoom);
		_notInRoomText.SetActive(!inRoom);
	}

	private void UpdatePriceLabels()
	{
		SetPriceLabels(GetPriceString(1, _steamOneOffer), GetPriceString(5, _steamFiveOffer), GetPriceString(10, _steamTenOffer));
	}

	private void SetPriceLabels(string onePrice, string fivePrice, string tenPrice)
	{
		_buyOneButton.UpdateText("x1 " + onePrice, _iconPadding);
		_buyFiveButton.UpdateText("x5 " + fivePrice, _iconPadding);
		_buyTenButton.UpdateText("x10 " + tenPrice, _iconPadding);
	}

	private string GetPriceString(int quantity, SteamOffer steamOffer)
	{
		return steamOffer.price;
	}

	private void DebugPopulatePriceLabels()
	{
		SetPriceLabels("$9.99", "$44.99", "$79.99");
	}

	public void BuyOne()
	{
		StartPurchase(1, _steamOneOffer);
	}

	public void BuyFive()
	{
		StartPurchase(5, _steamFiveOffer);
	}

	public void BuyTen()
	{
		StartPurchase(10, _steamTenOffer);
	}

	private void StartPurchase(int quantity, SteamOffer steamOffer)
	{
		if (_purchaseInFlight || !NetworkSystem.Instance.InRoom)
		{
			Debug.Log($"VIMGiftWatch: Not starting a gift purchase. In flight: {_purchaseInFlight}, in room: {NetworkSystem.Instance.InRoom}");
			return;
		}
		Debug.Log($"VIMGiftWatch: Starting purchase of {quantity} gift subs");
		_purchaseInFlight = true;
		if (!SteamManager.Initialized)
		{
			Debug.LogError("VIMGiftWatch: Can't start a Steam gift purchase, Steam isn't initialized");
			EndPurchase();
			return;
		}
		if (_steamPurchaseAuthorized == null)
		{
			_steamPurchaseAuthorized = Callback<MicroTxnAuthorizationResponse_t>.Create(OnSteamPurchaseAuthorized);
		}
		processingGiftPurchase = true;
		if (!MothershipClientApiUnity.InitSteamPurchase(_steamOfferDisplayIdLive, steamOffer.offerIdLive, steamOffer.displayIndexLive, (InitSteamPurchaseResponse response) =>
		{
			Debug.Log("VIMGiftWatch: Steam gift purchase started, order " + response.SteamOrderId);
		}, (MothershipError error, int _) =>
		{
			Debug.LogError("VIMGiftWatch: Couldn't start the Steam gift purchase: " + error.Message + " " + error.MothershipErrorCode + " Trace ID: " + error.TraceId);
			EndPurchase();
		}))
		{
			Debug.LogError("VIMGiftWatch: Couldn't send the Steam gift purchase request to Mothership");
			EndPurchase();
		}
	}

	private void EndPurchase()
	{
		_purchaseInFlight = false;
		processingGiftPurchase = false;
	}

	private void OnPurchaseFinalized()
	{
		EndPurchase();
		VIMGiftSubManager.Instance.DeployGifts();
	}

	private static string MetaSku(int quantity)
	{
		return $"giftsub_{quantity}";
	}

	private void OnMetaProducts(Message<ProductList> msg)
	{
		if (msg.IsError)
		{
			Debug.LogError("VIMGiftWatch: Couldn't get the gift sub prices: " + msg.GetError()?.Message);
			return;
		}
		foreach (Product datum in msg.Data)
		{
			_metaPrices[datum.Sku] = datum.FormattedPrice;
		}
		UpdatePriceLabels();
	}

	private void OnMetaPurchaseComplete(Message<Purchase> msg)
	{
		if (msg.IsError)
		{
			Error error = msg.GetError();
			Debug.Log($"VIMGiftWatch: Meta gift purchase didn't go through. Error Code: {error?.Code}, Message: {error?.Message}");
			EndPurchase();
		}
		else if (!MothershipClientApiUnity.RefreshMetaIAP((MothershipRefreshIAPResponse _) =>
		{
			OnPurchaseFinalized();
		}, (MothershipError mothershipError, int _) =>
		{
			Debug.LogError("VIMGiftWatch: Couldn't refresh Meta purchases with Mothership: " + mothershipError.Message + " " + mothershipError.MothershipErrorCode + " Trace ID: " + mothershipError.TraceId);
			EndPurchase();
		}))
		{
			Debug.LogError("VIMGiftWatch: Couldn't send the Meta purchase refresh to Mothership");
			EndPurchase();
		}
	}

	private void OnSteamPurchaseAuthorized(MicroTxnAuthorizationResponse_t response)
	{
		if (processingGiftPurchase)
		{
			if (response.m_bAuthorized == 0)
			{
				Debug.Log("VIMGiftWatch: The Steam gift purchase was cancelled");
				EndPurchase();
			}
			else if (!MothershipClientApiUnity.FinalizeSteamPurchase(response.m_ulOrderID.ToString(), (FinalizeSteamPurchaseResponse _) =>
			{
				OnPurchaseFinalized();
			}, (MothershipError error, int _) =>
			{
				Debug.LogError("VIMGiftWatch: Couldn't finalize the Steam gift purchase. Trace ID: " + error.TraceId + ", Error Code: " + error.MothershipErrorCode);
				EndPurchase();
			}))
			{
				Debug.LogError($"VIMGiftWatch: Couldn't send the Steam gift purchase finalize to Mothership, order {response.m_ulOrderID}");
				EndPurchase();
			}
		}
	}
}
