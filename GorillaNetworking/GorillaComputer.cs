using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GorillaGameModes;
using GorillaNetworking.ScheduledEvents;
using GorillaTag.Audio;
using GorillaTagScripts;
using GorillaTagScripts.Subscription;
using GorillaTagScripts.VirtualStumpCustomMaps;
using KID.Model;
using Photon.Pun;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.CloudScriptModels;
using PlayFab.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;

namespace GorillaNetworking;

public class GorillaComputer : MonoBehaviour, IGorillaSliceableSimple
{
	private enum BananaWarsEvent
	{
		None,
		CheapGreen,
		CheapGrosMichael,
		CheapBlueJava,
		BlueJavaHigh,
		GoldenHigh,
		Pickpocket,
		Officers,
		Slingshot,
		GlowingBanana,
		Backpack,
		Crate,
		CheapRed
	}

	private sealed class BananaWarsArea
	{
		public readonly float[] PriceScale;

		private readonly float[] eventWeights;

		public BananaWarsArea(float[] priceScale, params (BananaWarsEvent e, float weight)[] events)
		{
			PriceScale = priceScale;
			eventWeights = new float[Enum.GetValues(typeof(BananaWarsEvent)).Length];
			for (int i = 0; i < eventWeights.Length; i++)
			{
				eventWeights[i] = 1f;
			}
			for (int j = 0; j < events.Length; j++)
			{
				var (bananaWarsEvent, num) = events[j];
				eventWeights[(int)bananaWarsEvent] = num;
			}
		}

		public float EventWeight(BananaWarsEvent e)
		{
			return eventWeights[(int)e];
		}
	}

	private readonly struct BananaWarsHelpPage
	{
		public readonly string Title;

		public readonly string[] Points;

		public readonly bool IsTable;

		public BananaWarsHelpPage(string title, params string[] points)
		{
			Title = title;
			Points = points;
			IsTable = false;
		}

		private BananaWarsHelpPage(string title, bool isTable, string[] rows)
		{
			Title = title;
			Points = rows;
			IsTable = isTable;
		}

		public static BananaWarsHelpPage Table(string title, string[] rows)
		{
			return new BananaWarsHelpPage(title, isTable: true, rows);
		}
	}

	private enum BananaWarsPage
	{
		Title,
		Intro,
		Market,
		PickBuy,
		PickSell,
		Amount,
		Jet,
		LoanMonke,
		Bank,
		Message,
		Question,
		Chase,
		GameOver,
		HighScores,
		Help,
		ConfirmNewGame
	}

	private enum BananaWarsAmountAction
	{
		Buy,
		Sell,
		Borrow,
		Repay,
		Deposit,
		Withdraw
	}

	private enum BananaWarsQuestion
	{
		Slingshot,
		Backpack,
		GlowingBanana,
		Bandage
	}

	private struct BananaWarsRun
	{
		public int Score;

		public int Days;

		public long Money;
	}

	[Serializable]
	private class BananaWarsSave
	{
		public int Version;

		public int Day;

		public int Location;

		public long Cash;

		public long Bank;

		public long Debt;

		public int Space;

		public int Slingshots;

		public int Damage;

		public long[] Prices;

		public int[] Held;

		public bool ForecastReady;

		public int[] Forecast;

		public int[] Rumor;

		public string Page;

		public string AfterMessage;

		public string Question;

		public string Message;

		public int Officers;

		public string ChaseIntro;

		public string ChaseResult;
	}

	public enum ComputerState
	{
		Startup,
		Color,
		Name,
		Turn,
		Mic,
		Room,
		Queue,
		Group,
		Voice,
		AutoMute,
		Credits,
		Visuals,
		Time,
		NameWarning,
		Loading,
		Support,
		Troop,
		KID,
		Redemption,
		Language,
		Snake,
		Messages,
		BananaWars,
		Crossplay,
		Games
	}

	private enum NameCheckResult
	{
		Success,
		Warning,
		Ban
	}

	public enum RedemptionResult
	{
		Empty,
		Invalid,
		Checking,
		AlreadyUsed,
		TooEarly,
		TooLate,
		AlreadyGranted,
		Success
	}

	public enum FailureScreen
	{
		Error,
		Disconnected,
		VersionMismatch
	}

	[Serializable]
	public class StateOrderItem
	{
		public ComputerState State;

		[Tooltip("Case not important - ToUpper applied at runtime")]
		public string OverrideName = "";

		public LocalizedString StringReference;

		private Locale _previousLocale;

		private string _cachedTranslation = "";

		public StateOrderItem()
		{
		}

		public StateOrderItem(ComputerState state)
		{
			State = state;
		}

		public StateOrderItem(ComputerState state, string overrideName)
		{
			State = state;
			OverrideName = overrideName;
		}

		public string GetName()
		{
			if (_previousLocale == LocalizationSettings.SelectedLocale && !string.IsNullOrEmpty(_cachedTranslation))
			{
				return _cachedTranslation;
			}
			if (StringReference == null || StringReference.IsEmpty)
			{
				return GetPreLocalisedName();
			}
			_previousLocale = LocalizationSettings.SelectedLocale;
			_cachedTranslation = StringReference.GetLocalizedString()?.ToUpper();
			if (string.IsNullOrEmpty(_cachedTranslation))
			{
				if (LocalisationManager.ApplicationRunning)
				{
					Debug.LogError("[LOCALIZATION::STATE_ORDER_ITEM] Failed to get translation for selected locale [" + (_previousLocale?.LocaleName ?? "NULL") + ", for item [" + State.GetName() + "]");
				}
				_cachedTranslation = "";
			}
			return _cachedTranslation;
		}

		public string GetPreLocalisedName()
		{
			if (!string.IsNullOrEmpty(OverrideName))
			{
				return OverrideName.ToUpper();
			}
			return State.ToString().ToUpper();
		}
	}

	private enum MailCheckoutState
	{
		None,
		SteamWarning,
		InProgress,
		Done,
		AlreadySubscribed,
		Busy,
		Unavailable
	}

	private enum SnakeGameState
	{
		Title,
		Waiting,
		Playing,
		GameOver
	}

	private enum EKidScreenState
	{
		Ready,
		Show_OTP,
		Show_Setup_Screen
	}

	private sealed class CachedLocalisedText
	{
		private readonly string _key;

		private readonly string _fallback;

		private readonly string _context;

		private Locale _locale;

		private string _text;

		public string Value
		{
			get
			{
				Locale currentLanguage = LocalisationManager.CurrentLanguage;
				if (_locale == null || _locale != currentLanguage || string.IsNullOrEmpty(_text))
				{
					_text = GetLocalisedText(_key, _fallback, _context);
					_locale = currentLanguage;
				}
				return _text;
			}
		}

		public CachedLocalisedText(string key, string fallback, string context)
		{
			_key = key;
			_fallback = fallback;
			_context = context;
		}
	}

	private static readonly string[] BananaWarsTitleBanana = new string[4] { " ___   _   _  _   _   _  _   _   ", "| _ ) /_\\ | \\| | /_\\ | \\| | /_\\  ", "| _ \\/ _ \\| .` |/ _ \\| .` |/ _ \\ ", "|___/_/ \\_\\_|\\_/_/ \\_\\_|\\_/_/ \\_\\" };

	private static readonly string[] BananaWarsTitleWars = new string[4] { "__      ___   ___  ___ ", "\\ \\    / /_\\ | _ \\/ __|", " \\ \\/\\/ / _ \\|   /\\__ \\", "  \\_/\\_/_/ \\_\\_|_\\|___/" };

	private static readonly string[] BananaWarsTitleArt = new string[8] { "  *", "   #*", "   # #", "   #  *", "  #  #", " *  #", "# #", "#*" };

	private const string BananaWarsVersionText = "V1.0";

	private const char BananaWarsBorderChar = '#';

	private const int BananaWarsWidth = 42;

	private const int BananaWarsRows = 13;

	private const int BananaWarsDays = 30;

	private const long BananaWarsStartCash = 2000L;

	private const long BananaWarsStartDebt = 5000L;

	private const int BananaWarsStartSpace = 100;

	private const double BananaWarsDebtInterest = 1.1;

	private const double BananaWarsBankInterest = 1.06;

	private const long BananaWarsMostBorrow = 5000L;

	private const int BananaWarsChaseMinBananas = 50;

	private const int BananaWarsDamagePerHit = 3;

	private const int BananaWarsMostDamage = 50;

	private const long BananaWarsBandageCost = 1000L;

	private const long BananaWarsBandageMinCash = 1200L;

	private const long BananaWarsSlingshotCost = 400L;

	private const long BananaWarsSlingshotMinCash = 500L;

	private const int BananaWarsSlingshotSpace = 5;

	private const long BananaWarsBackpackCost = 200L;

	private const long BananaWarsBackpackMinCash = 300L;

	private const int BananaWarsBackpackSpace = 10;

	private const float BananaWarsRumorAccuracy = 0.7f;

	private const int BananaWarsFindMinSpace = 8;

	private const string BananaWarsBestScorePref = "bananaWarsBestScore";

	private const string BananaWarsRunsPref = "bananaWarsRuns";

	private const int BananaWarsMostRuns = 10;

	private const string BananaWarsSavePref = "bananaWarsSave";

	private const int BananaWarsSaveVersion = 1;

	[Header("Banana Wars Sounds")]
	[Tooltip("Banana Wars opens (the secret code is entered)")]
	public AudioClip BananaWarsOpenClip;

	[Tooltip("A new game starts")]
	public AudioClip BananaWarsStartClip;

	[Tooltip("Money goes out: buying bananas, paying the loan monke, putting money in the bank, or saying yes to an offer")]
	public AudioClip BananaWarsBuyClip;

	[Tooltip("Money comes in: selling bananas, borrowing from the loan monke or taking money out of the bank")]
	public AudioClip BananaWarsSellClip;

	[Tooltip("Arriving somewhere new with nothing happening there, or getting away from a chase")]
	public AudioClip BananaWarsJetClip;

	[Tooltip("Something happens on arrival: a price change, a theft, a find or an offer")]
	public AudioClip BananaWarsEventClip;

	[Tooltip("A chase starts")]
	public AudioClip BananaWarsChaseClip;

	[Tooltip("You get hit in a chase")]
	public AudioClip BananaWarsHitClip;

	[Tooltip("You tag an officer in a chase")]
	public AudioClip BananaWarsTagClip;

	[Tooltip("Something can't be done, e.g. not enough money or backpack space")]
	public AudioClip BananaWarsErrorClip;

	[Tooltip("The game ends")]
	public AudioClip BananaWarsGameOverClip;

	[Tooltip("The game ends with a new best score, instead of the game over sound")]
	public AudioClip BananaWarsNewBestClip;

	[Range(0f, 1f)]
	public float BananaWarsSoundVolume = 0.5f;

	private static readonly string[] BananaWarsBananas = new string[6] { "GOLDEN", "BLUE JAVA", "RED", "GROS MICHAEL", "CAVENDISH", "GREEN" };

	private const int BananaWarsGolden = 0;

	private const int BananaWarsBlueJava = 1;

	private const int BananaWarsRed = 2;

	private const int BananaWarsGrosMichael = 3;

	private const int BananaWarsCavendish = 4;

	private const int BananaWarsGreen = 5;

	private static readonly string[] BananaWarsLocations = new string[6] { "FOREST", "CAVES", "CANYONS", "CITY", "BEACH", "MOUNTAINS" };

	private const int BananaWarsHome = 0;

	private static readonly BananaWarsEvent[] BananaWarsEventByRoll = new BananaWarsEvent[21]
	{
		BananaWarsEvent.None,
		BananaWarsEvent.CheapGreen,
		BananaWarsEvent.CheapGrosMichael,
		BananaWarsEvent.CheapBlueJava,
		BananaWarsEvent.BlueJavaHigh,
		BananaWarsEvent.BlueJavaHigh,
		BananaWarsEvent.GoldenHigh,
		BananaWarsEvent.GoldenHigh,
		BananaWarsEvent.Pickpocket,
		BananaWarsEvent.Officers,
		BananaWarsEvent.Officers,
		BananaWarsEvent.Officers,
		BananaWarsEvent.Slingshot,
		BananaWarsEvent.Slingshot,
		BananaWarsEvent.GlowingBanana,
		BananaWarsEvent.Backpack,
		BananaWarsEvent.Crate,
		BananaWarsEvent.CheapRed,
		BananaWarsEvent.None,
		BananaWarsEvent.None,
		BananaWarsEvent.None
	};

	private static readonly BananaWarsArea[] BananaWarsAreas = new BananaWarsArea[6]
	{
		new BananaWarsArea(BananaWarsPriceScale(), (BananaWarsEvent.Officers, 0.5f), (BananaWarsEvent.Pickpocket, 0.5f)),
		new BananaWarsArea(BananaWarsPriceScale(0.8f), (BananaWarsEvent.Crate, 2f), (BananaWarsEvent.Pickpocket, 2f)),
		new BananaWarsArea(BananaWarsPriceScale(1f, 1.15f), (BananaWarsEvent.BlueJavaHigh, 2f), (BananaWarsEvent.Officers, 1.5f)),
		new BananaWarsArea(BananaWarsPriceScale(1.15f, 1.15f, 1.15f, 1.15f, 1.15f, 1.15f), (BananaWarsEvent.Pickpocket, 2f), (BananaWarsEvent.Slingshot, 1.5f), (BananaWarsEvent.Backpack, 2f)),
		new BananaWarsArea(BananaWarsPriceScale(1f, 1f, 1f, 0.8f, 1f, 0.7f), (BananaWarsEvent.CheapGreen, 2f), (BananaWarsEvent.CheapGrosMichael, 2f), (BananaWarsEvent.GlowingBanana, 2f)),
		new BananaWarsArea(BananaWarsPriceScale(1.1f), (BananaWarsEvent.GoldenHigh, 2f), (BananaWarsEvent.Officers, 0.5f))
	};

	private static readonly string[] BananaWarsSlingshotNames = new string[3] { "SLINGSHOT", "BANANA BLASTER", "SNOWBALL CANNON" };

	private const string BananaWarsOfficerName = "OFFICER PEEL";

	private static readonly int[] BananaWarsChaseSizes = new int[3] { 2, 4, 5 };

	private static readonly (int MinScore, string Title)[] BananaWarsScoreTitles = new (int, string)[8]
	{
		(90, "BANANA KINGPIN"),
		(75, "BANANA BARON"),
		(60, "TOP BANANA"),
		(45, "BUNCH BOSS"),
		(30, "PEEL PUSHER"),
		(15, "STREET MONKE"),
		(1, "BANANA BUM"),
		(0, "BROKE MONKE")
	};

	private static readonly BananaWarsHelpPage[] BananaWarsHelpPages = new BananaWarsHelpPage[9]
	{
		new BananaWarsHelpPage("HOW TO PLAY", "YOU OWE THE LOAN MONKE $5,000. YOU HAVE 30 DAYS TO GET AS RICH AS YOU CAN.", "BUY BANANAS CHEAP, JET TO ANOTHER MAP AND SELL THEM FOR MORE.", "EVERY JET TAKES A DAY. PRICES CHANGE EVERY TIME YOU ARRIVE.", "YOUR BACKPACK HOLDS 100 BANANAS TO START."),
		new BananaWarsHelpPage("KEYS", "B: BUY   S: SELL   J: JET", "L: LOAN MONKE   K: BANK (FOREST ONLY)", "1-6: PICK A BANANA OR A PLACE", "TYPE AN AMOUNT (M FOR THE MOST), THEN ENTER", "DELETE: BACK, OR LEAVE. YOUR GAME SAVES EVERY TIME YOU ARRIVE.", "Q: THIS HELP, FROM THE TITLE OR THE MARKET"),
		new BananaWarsHelpPage("MONEY", "YOUR DEBT GROWS 10% EVERY JET. $5,000 BECOMES OVER $80,000 BY DAY 30!", "THE BANK PAYS 6% EVERY JET, BUT BANKED MONEY CAN'T BUY BANANAS.", "THE LOAN MONKE LENDS UP TO $5,000 AT A TIME.", "SNEAKY MONKES CAN STEAL A THIRD OF YOUR CASH, BUT NEVER YOUR BANK."),
		new BananaWarsHelpPage("DANGER", "CARRY 50+ BANANAS AND OFFICER PEEL MAY CHASE YOU.", "R: RUN (HALF THE TIME YOU GET AWAY). F: FIGHT, IF YOU HAVE A SLINGSHOT.", "EACH HIT IS 3 DAMAGE. 50 DAMAGE ENDS THE GAME.", "TAG THEM ALL AND YOU CAN BUY A BANDAGE TO HEAL."),
		new BananaWarsHelpPage("EVENTS", "THE JET PAGE SHOWS RUMORS FOR EACH MAP. THEY'RE RIGHT 70% OF THE TIME.", "PRICE SPIKES AND CRASHES, OFFERS, FINDS AND THIEVES HAPPEN ON ARRIVAL.", "THE GLOWING BANANA CAN MAKE YOU RICH... OR END YOUR GAME."),
		new BananaWarsHelpPage("AREAS", "FOREST: SAFE HOME, LOAN MONKE AND BANK", "CAVES: CHEAP GOLDEN, CRATES, THIEVES", "CANYONS: BLUE JAVA SELLS HIGH, OFFICERS", "CITY: HIGH PRICES, THIEVES, OFFERS", "BEACH: CHEAP GREEN AND GROS MICHAEL, GLOWING BANANAS", "MOUNTAINS: GOLDEN SELLS HIGH, FEW OFFICERS"),
		new BananaWarsHelpPage("SCORING", "YOUR SCORE COMES FROM YOUR MONEY AFTER DEBT: CASH + BANK - DEBT.", "$100K SCORES 33, $1M SCORES 67 AND $10M SCORES 100/100.", "YOUR SCORE EARNS A TITLE, FROM BROKE MONKE UP TO BANANA KINGPIN (90+).", "BANANAS LEFT IN YOUR BACKPACK ARE WORTH NOTHING AT THE END!", "H ON THE TITLE SCREEN SHOWS YOUR BEST RUNS."),
		BananaWarsHelpPage.Table("TITLES", GetBananaWarsScoreTitleTable()),
		new BananaWarsHelpPage("TIPS", "PAY THE LOAN MONKE BACK AS SOON AS YOU CAN.", "GOLDEN AND BLUE JAVA SPIKES ARE WHERE THE BIG MONEY IS.", "BUY A SLINGSHOT BEFORE CARRYING 50+ BANANAS.", "BANK SPARE CASH IN THE FOREST TO KEEP IT SAFE.", "SELL EVERYTHING BEFORE DAY 30 ENDS!")
	};

	private static readonly string[] BananaWarsMarketHint = new string[3] { "B: BUY", "S: SELL", "J: JET" };

	private static readonly string[] BananaWarsHomeHint = new string[2] { "L: LOAN", "K: BANK" };

	private BananaWarsPage _bananaWarsPage;

	private bool _bananaWarsInGame;

	private int _bananaWarsDay;

	private int _bananaWarsLocation;

	private long _bananaWarsCash;

	private long _bananaWarsBank;

	private long _bananaWarsDebt;

	private int _bananaWarsSpace;

	private int _bananaWarsSlingshots;

	private int _bananaWarsDamage;

	private readonly long[] _bananaWarsPrices = new long[6];

	private readonly int[] _bananaWarsHeld = new int[6];

	private readonly int[] _bananaWarsForecast = new int[BananaWarsLocations.Length];

	private readonly int[] _bananaWarsRumor = new int[BananaWarsLocations.Length];

	private bool _bananaWarsForecastReady;

	private BananaWarsAmountAction _bananaWarsAmountAction;

	private int _bananaWarsAmountBanana;

	private string _bananaWarsAmountText = string.Empty;

	private string _bananaWarsMessage = string.Empty;

	private BananaWarsPage _bananaWarsAfterMessage = BananaWarsPage.Market;

	private BananaWarsQuestion _bananaWarsQuestion;

	private string _bananaWarsStatus = string.Empty;

	private int _bananaWarsOfficers;

	private string _bananaWarsChaseIntro = string.Empty;

	private string _bananaWarsChaseResult = string.Empty;

	private string _bananaWarsEndReason = string.Empty;

	private long _bananaWarsNetWorth;

	private int _bananaWarsScore;

	private int _bananaWarsBestScore = -1;

	private bool _bananaWarsNewBest;

	private List<BananaWarsRun> _bananaWarsRuns;

	private bool _bananaWarsSaveLoaded;

	private BananaWarsPage _bananaWarsResumePage = BananaWarsPage.Market;

	private int _bananaWarsHelpPage;

	private BananaWarsPage _bananaWarsHelpReturn;

	private int _bananaWarsLastRunRank = -1;

	private readonly string[] _bananaWarsRows = new string[13];

	private readonly List<(int row, int start, int length)> _bananaWarsHighlights = new List<(int, int, int)>();

	private readonly StringBuilder _bananaWarsScreen = new StringBuilder();

	private readonly List<string> _bananaWarsWrapped = new List<string>();

	private const int BananaWarsGlowingSleepDays = 3;

	private const int BananaWarsGlowingRewindDays = 3;

	private const int BananaWarsGlowingStrengthSpace = 50;

	private const double BananaWarsScoreLowMoney = 10000.0;

	private const double BananaWarsScoreTopMoney = 10000000.0;

	public const string CROSSPLAY_ENABLED_PLAYER_PREF_KEY = "crossplayEnabled";

	private static readonly bool CrossplayAlwaysOn = true;

	private static readonly bool CrossplayEnabledByDefault = true;

	private bool? crossplayEnabled;

	private const string VERSION_MISMATCH_KEY = "VERSION_MISMATCH";

	private const string CONNECTION_ISSUE_KEY = "CONNECTION_ISSUE";

	private const string NO_CONNECTION_KEY = "NO_CONNECTION";

	private const string STARTUP_INTRO_KEY = "STARTUP_INTRO";

	private const string STARTUP_PLAYERS_ONLINE_KEY = "STARTUP_PLAYERS_ONLINE";

	private const string STARTUP_USERS_BANNED_KEY = "STARTUP_USERS_BANNED";

	private const string STARTUP_PRESS_KEY_KEY = "STARTUP_PRESS_KEY";

	private const string STARTUP_MANAGED_KEY = "STARTUP_MANAGED";

	private const string COLOR_SELECT_INTRO_KEY = "COLOR_SELECT_INTRO";

	private const string COLOR_RED_KEY = "COLOR_RED";

	private const string COLOR_GREEN_KEY = "COLOR_GREEN";

	private const string COLOR_BLUE_KEY = "COLOR_BLUE";

	private const string ROOM_INTRO_KEY = "ROOM_INTRO";

	private const string ROOM_OPTION_KEY = "ROOM_OPTION";

	private const string ROOM_TEXT_CURRENT_ROOM_KEY = "ROOM_TEXT_CURRENT_ROOM";

	private const string PLAYERS_IN_ROOM_KEY = "PLAYERS_IN_ROOM";

	private const string NOT_IN_ROOM_KEY = "NOT_IN_ROOM";

	private const string PLAYERS_ONLINE_KEY = "PLAYERS_ONLINE";

	private const string ROOM_TO_JOIN_KEY = "ROOM_TO_JOIN";

	private const string ROOM_FULL_KEY = "ROOM_FULL";

	private const string ROOM_JOIN_NOT_ALLOWED_KEY = "ROOM_JOIN_NOT_ALLOWED";

	private const string NAME_SCREEN_KEY = "NAME_SCREEN";

	private const string CURRENT_NAME_KEY = "CURRENT_NAME";

	private const string NEW_NAME_KEY = "NEW_NAME";

	private const string NAME_CHECK_RATE_LIMITED_KEY = "NAME_CHECK_RATE_LIMITED";

	private const string TURN_SCREEN_KEY = "TURN_SCREEN";

	private const string TURN_SCREEN_TURNING_SPEED_KEY = "TURN_SCREEN_TURNING_SPEED";

	private const string TURN_SCREEN_TURN_TYPE_KEY = "TURN_SCREEN_TURN_TYPE";

	private const string TURN_SCREEN_TURN_SPEED_KEY = "TURN_SCREEN_TURN_SPEED";

	private const string TURN_TYPE_SNAP_TURN_KEY = "TURN_TYPE_SNAP_TURN";

	private const string TURN_TYPE_SMOOTH_TURN_KEY = "TURN_TYPE_SMOOTH_TURN";

	private const string TURN_TYPE_NO_TURN_KEY = "TURN_TYPE_NO_TURN";

	private const string QUEUE_SCREEN_KEY = "QUEUE_SCREEN";

	private const string BEAT_OBSTACLE_COURSE_KEY = "BEAT_OBSTACLE_COURSE";

	private const string COMPETITIVE_DESC_KEY = "COMPETITIVE_DESC";

	private const string QUEUE_SCREEN_ALL_QUEUES_KEY = "QUEUE_SCREEN_ALL_QUEUES";

	private const string QUEUE_SCREEN_DEFAULT_QUEUES_KEY = "QUEUE_SCREEN_DEFAULT_QUEUES";

	private const string CURRENT_QUEUE_KEY = "CURRENT_QUEUE";

	private const string DEFAULT_QUEUE_KEY = "DEFAULT_QUEUE";

	private const string MINIGAMES_QUEUE_KEY = "MINIGAMES_QUEUE";

	private const string COMPETITIVE_QUEUE_KEY = "COMPETITIVE_QUEUE";

	private const string MIC_SCREEN_OPTIONS_KEY = "MIC_SCREEN_OPTIONS";

	private const string MIC_SCREEN_CURRENT_KEY = "MIC_SCREEN_CURRENT";

	private const string MIC_SCREEN_PUSH_TO_MUTE_TOOLTIP_KEY = "MIC_SCREEN_PUSH_TO_MUTE_TOOLTIP";

	private const string MIC_SCREEN_MIC_DISABLED_KEY = "MIC_SCREEN_MIC_DISABLED";

	private const string MIC_SCREEN_NO_MIC_KEY = "MIC_SCREEN_NO_MIC";

	private const string MIC_SCREEN_NO_PERMISSIONS_KEY = "MIC_SCREEN_NO_PERMISSIONS";

	private const string MIC_SCREEN_PUSH_TO_TALK_TOOLTIP_KEY = "MIC_SCREEN_PUSH_TO_TALK_TOOLTIP";

	private const string MIC_SCREEN_INPUT_TEST_LABEL_KEY = "MIC_SCREEN_INPUT_TEST_LABEL";

	private const string MIC_SCREEN_INPUT_TEST_NO_MIC_KEY = "MIC_SCREEN_INPUT_TEST_NO_MIC";

	private const string PUSH_TO_TALK_MIC_KEY = "PUSH_TO_TALK_MIC";

	private const string PUSH_TO_MUTE_MIC_KEY = "PUSH_TO_MUTE_MIC";

	private const string OPEN_MIC_KEY = "OPEN_MIC";

	private const string AUTOMOD_SCREEN_INTRO_KEY = "AUTOMOD_SCREEN_INTRO";

	private const string AUTOMOD_SCREEN_OPTIONS_KEY = "AUTOMOD_SCREEN_OPTIONS";

	private const string AUTOMOD_SCREEN_CURRENT_KEY = "AUTOMOD_SCREEN_CURRENT";

	private const string AUTOMOD_AGGRESSIVE_KEY = "AUTOMOD_AGGRESSIVE";

	private const string AUTOMOD_MODERATE_KEY = "AUTOMOD_MODERATE";

	private const string AUTOMOD_OFF_KEY = "AUTOMOD_OFF";

	private const string TRUE_KEY = "TRUE";

	private const string FALSE_KEY = "FALSE";

	private const string VOICE_CHAT_SCREEN_INTRO_KEY = "VOICE_CHAT_SCREEN_INTRO";

	private const string VOICE_CHAT_SCREEN_OPTIONS_KEY = "VOICE_CHAT_SCREEN_OPTIONS";

	private const string VOICE_CHAT_SCREEN_CURRENT_KEY = "VOICE_CHAT_SCREEN_CURRENT";

	private const string VOICE_OPTION_HUMAN_KEY = "VOICE_OPTION_HUMAN";

	private const string VOICE_OPTION_MONKE_KEY = "VOICE_OPTION_MONKE";

	private const string VOICE_OPTION_OFF_KEY = "VOICE_OPTION_OFF";

	private const string VISUALS_SCREEN_INTRO_KEY = "VISUALS_SCREEN_INTRO";

	private const string VISUALS_SCREEN_OPTIONS_KEY = "VISUALS_SCREEN_OPTIONS";

	private const string VISUALS_SCREEN_CURRENT_KEY = "VISUALS_SCREEN_CURRENT";

	private const string VISUALS_SCREEN_VOLUME_KEY = "VISUALS_SCREEN_VOLUME";

	private const string TIME_SCREEN_KEY = "TIME_SCREEN";

	private const string PLATFORM_STEAM_KEY = "PLATFORM_STEAM";

	private const string PLATFORM_QUEST_KEY = "PLATFORM_QUEST";

	private const string PLATFORM_PSVR_KEY = "PLATFORM_PSVR";

	private const string PLATFORM_PICO_KEY = "PLATFORM_PICO";

	private const string PLATFORM_OCULUS_PC_KEY = "PLATFORM_OCULUS_PC";

	private const string SUPPORT_SCREEN_INTRO_KEY = "SUPPORT_SCREEN_INTRO";

	private const string SUPPORT_SCREEN_DETAILS_PLAYER_ID_KEY = "SUPPORT_SCREEN_DETAILS_PLAYERID";

	private const string SUPPORT_SCREEN_DETAILS_VERSION_KEY = "SUPPORT_SCREEN_DETAILS_VERSION";

	private const string SUPPORT_SCREEN_DETAILS_PLATFORM_KEY = "SUPPORT_SCREEN_DETAILS_PLATFORM";

	private const string SUPPORT_SCREEN_DETAILS_BUILD_DATE_KEY = "SUPPORT_SCREEN_DETAILS_BUILD_DATE";

	private const string SUPPORT_SCREEN_DETAILS_MOTHERSHIP_SESSION_ID_KEY = "SUPPORT_SCREEN_DETAILS_MOTHERSHIP_SESSION_ID";

	private const string SUPPORT_SCREEN_INITIAL_KEY = "SUPPORT_SCREEN_INITIAL";

	private const string SUPPORT_SCREEN_INITIAL_WARNING_KEY = "SUPPORT_SCREEN_INITIAL_WARNING";

	private const string OCULUS_BUILD_CODE_KEY = "OCULUS_BUILD_CODE";

	private const string LOADING_SCREEN_KEY = "LOADING_SCREEN";

	private const string WARNING_SCREEN_KEY = "WARNING_SCREEN";

	private const string WARNING_SCREEN_CONFIRMATION_KEY = "WARNING_SCREEN_CONFIRMATION";

	private const string WARNING_SCREEN_TYPE_YES_KEY = "WARNING_SCREEN_TYPE_YES";

	private const string COMPUTER_KEYBOARD_DELETE_KEY = "COMPUTER_KEYBOARD_DELETE";

	private const string COMPUTER_KEYBOARD_ENTER_KEY = "COMPUTER_KEYBOARD_ENTER";

	private const string COMPUTER_KEYBOARD_OPTION1_KEY = "COMPUTER_KEYBOARD_OPTION1";

	private const string COMPUTER_KEYBOARD_OPTION2_KEY = "COMPUTER_KEYBOARD_OPTION2";

	private const string COMPUTER_KEYBOARD_OPTION3_KEY = "COMPUTER_KEYBOARD_OPTION3";

	private const string WARNING_SCREEN_YES_INPUT_KEY = "WARNING_SCREEN_YES_INPUT";

	private const string GROUP_SCREEN_ENTER_PARTY_KEY = "GROUP_SCREEN_ENTER_PARTY";

	private const string GROUP_SCREEN_ENTER_NOPARTY_KEY = "GROUP_SCREEN_ENTER_NOPARTY";

	private const string GROUP_SCREEN_CANNOT_JOIN_KEY = "GROUP_SCREEN_CANNOT_JOIN";

	private const string GROUP_SCREEN_ACTIVE_ZONES_KEY = "GROUP_SCREEN_ACTIVE_ZONES";

	private const string GROUP_SCREEN_DESTINATIONS_KEY = "GROUP_SCREEN_DESTINATIONS";

	private const string NAME_SCREEN_TOGGLE_NAMETAGS_KEY = "NAME_SCREEN_TOGGLE_NAMETAGS";

	private const string NAME_SCREEN_KID_PROHIBITED_VERB_KEY = "NAME_SCREEN_KID_PROHIBITED_VERB";

	private const string NAME_SCREEN_DISABLED_KEY = "NAME_SCREEN_DISABLED";

	private const string ON_KEY = "ON_KEY";

	private const string OFF_KEY = "OFF_KEY";

	private const string KID_PROHIBITED_MESSAGE_KEY = "KID_PROHIBITED_MESSAGE";

	private const string KID_PERMISSION_NEEDED_KEY = "KID_PERMISSION_NEEDED";

	private const string KID_WAITING_PERMISSION_KEY = "KID_WAITING_PERMISSION";

	private const string KID_REFRESH_PERMISSIONS_KEY = "KID_REFRESH_PERMISSIONS";

	private const string KID_CHECK_AGAIN_COOLDOWN_KEY = "KID_CHECK_AGAIN_COOLDOWN";

	private const string STARTUP_TROOP_TEXT_KEY = "STARTUP_TROOP_TEXT";

	private const string ROOM_GROUP_TRAVEL_KEY = "ROOM_GROUP_TRAVEL";

	private const string ROOM_PARTY_WARNING_KEY = "ROOM_PARTY_WARNING";

	private const string ROOM_GAME_LABEL_KEY = "ROOM_GAME_LABEL";

	private const string ROOM_SCREEN_KID_PROHIBITED_VERB_KEY = "ROOM_SCREEN_KID_PROHIBITED_VERB";

	private const string ROOM_SCREEN_DISABLED_KEY = "ROOM_SCREEN_DISABLED";

	private const string REDEMPTION_INTRO_KEY = "REDEMPTION_INTRO";

	private const string REDEMPTION_CODE_LABEL_KEY = "REDEMPTION_CODE_LABEL";

	private const string REDEMPTION_CODE_INVALID_KEY = "REDEMPTION_CODE_INVALID";

	private const string REDEMPTION_CODE_VALIDATING_KEY = "REDEMPTION_CODE_VALIDATING";

	private const string REDEMPTION_CODE_ALREADY_USED_KEY = "REDEMPTION_CODE_ALREADY_USED";

	private const string REDEMPTION_CODE_TOO_EARLY_KEY = "REDEMPTION_CODE_TOO_EARLY";

	private const string REDEMPTION_CODE_TOO_LATE_KEY = "REDEMPTION_CODE_TOO_LATE";

	private const string REDEMPTION_CODE_ALREADY_GRANTED_KEY = "REDEMPTION_CODE_ALREADY_GRANTED";

	private const string REDEMPTION_CODE_SUCCESS_KEY = "REDEMPTION_CODE_SUCCESS";

	private const string LIMITED_ONLINE_FUNC_KEY = "LIMITED_ONLINE_FUNC";

	private const string CURRENT_MODE_KEY = "CURRENT_MODE";

	private const string SUPPORT_META_ACCOUNT_TYPE_KEY = "SUPPORT_META_ACCOUNT_TYPE";

	private const string SUPPORT_FINAL_QUEST_ONE_KEY = "SUPPORT_FINAL_QUEST_ONE";

	private const string SUPPORT_KID_ACCOUNT_TYPE_KEY = "SUPPORT_KID_ACCOUNT_TYPE";

	private const string VOICE_SCREEN_KID_PROHIBITED_VERB_KEY = "VOICE_SCREEN_KID_PROHIBITED_VERB";

	private const string VOICE_SCREEN_DISABLED_KEY = "VOICE_SCREEN_DISABLED";

	private const string MIC_SCREEN_GUARDIAN_FEATURE_DESC_KEY = "MIC_SCREEN_GUARDIAN_FEATURE_DESC";

	private const string VOICE_SCREEN_KID_CURRENT_VOICE_KEY = "VOICE_SCREEN_KID_CURRENT_VOICE";

	private const string TROOP_SCREEN_INTRO_KEY = "TROOP_SCREEN_INTRO";

	private const string TROOP_SCREEN_INSTRUCTIONS_KEY = "TROOP_SCREEN_INSTRUCTIONS";

	private const string TROOP_SCREEN_CURRENT_TROOP_KEY = "TROOP_SCREEN_CURRENT_TROOP";

	private const string TROOP_SCREEN_IN_QUEUE_KEY = "TROOP_SCREEN_IN_QUEUE";

	private const string TROOP_SCREEN_PLAYERS_IN_TROOP_KEY = "TROOP_SCREEN_PLAYERS_IN_TROOP";

	private const string TROOP_SCREEN_DEFAULT_QUEUE_KEY = "TROOP_SCREEN_DEFAULT_QUEUE";

	private const string TROOP_SCREEN_CURRENT_QUEUE_KEY = "TROOP_SCREEN_CURRENT_QUEUE";

	private const string TROOP_SCREEN_TROOP_QUEUE_KEY = "TROOP_SCREEN_TROOP_QUEUE";

	private const string TROOP_SCREEN_LEAVE_KEY = "TROOP_SCREEN_LEAVE";

	private const string TROOP_SCREEN_NOT_IN_TROOP_KEY = "TROOP_SCREEN_NOT_IN_TROOP";

	private const string TROOP_SCREEN_JOIN_TROOP_KEY = "TROOP_SCREEN_JOIN_TROOP";

	private const string TROOP_SCREEN_KID_PROHIBITED_VERB_KEY = "TROOP_SCREEN_KID_PROHIBITED_VERB";

	private const string TROOP_SCREEN_DISABLED_KEY = "TROOP_SCREEN_DISABLED";

	private const string TROOP_SCREEN_KID_DESC_KEY = "TROOP_SCREEN_KID_DESC";

	private const bool HIDE_SCREENS = false;

	public const string NAMETAG_PLAYER_PREF_KEY = "nameTagsOn";

	[OnEnterPlay_SetNull]
	public static volatile GorillaComputer instance;

	[OnEnterPlay_Set(false)]
	public static bool hasInstance = false;

	[OnEnterPlay_SetNull]
	private static Action<bool> onNametagSettingChangedAction;

	private bool tryGetTimeAgain;

	public Material unpressedMaterial;

	public Material pressedMaterial;

	public string offlineTextInitialString;

	public GorillaText screenText;

	public GorillaText functionSelectText;

	[Tooltip("Monospaced font the terminals use for the start and failure screens, so their border and face line up")]
	public TMP_FontAsset monospaceScreenFont;

	private readonly CachedLocalisedText _versionMismatchText = new CachedLocalisedText("VERSION_MISMATCH", "PLEASE UPDATE TO THE LATEST VERSION OF GORILLA TAG. YOU'RE ON AN OLD VERSION. FEEL FREE TO RUN AROUND, BUT YOU WON'T BE ABLE TO PLAY WITH ANYONE ELSE.", "Version Mismatch");

	private readonly CachedLocalisedText _unableToConnectText = new CachedLocalisedText("CONNECTION_ISSUE", "UNABLE TO CONNECT TO THE INTERNET. PLEASE CHECK YOUR CONNECTION AND RESTART THE GAME.", "Connection Issue");

	public Material wrongVersionMaterial;

	[Tooltip("The screen while there's no internet connection or the game needs updating (yellow). Bans and other errors use wrongVersionMaterial (red)")]
	public Material disconnectedMaterial;

	[Tooltip("Editor only: show the no-connection screen as if the internet connection was lost, until unticked")]
	public bool disconnectedTest;

	public MeshRenderer computerScreenRenderer;

	public long startupMillis;

	public DateTime startupTime;

	public GameModeType lastPressedGameModeType;

	public string lastPressedGameMode;

	public WatchableStringSO currentGameMode;

	public WatchableStringSO currentGameModeText;

	public int includeUpdatedServerSynchTest;

	public PhotonNetworkController networkController;

	public float updateCooldown = 1f;

	private float defaultUpdateCooldown;

	private float micUpdateCooldown = 0.01f;

	public float lastUpdateTime;

	public bool isConnectedToMaster;

	public bool internetFailure;

	public bool limitOnlineScreens;

	[Header("State vars")]
	public bool initialized;

	public List<StateOrderItem> OrderList = new List<StateOrderItem>
	{
		new StateOrderItem(ComputerState.Room),
		new StateOrderItem(ComputerState.Name),
		new StateOrderItem(ComputerState.Language, "Lang"),
		new StateOrderItem(ComputerState.Turn),
		new StateOrderItem(ComputerState.Mic),
		new StateOrderItem(ComputerState.Queue),
		new StateOrderItem(ComputerState.Troop),
		new StateOrderItem(ComputerState.Group),
		new StateOrderItem(ComputerState.Voice),
		new StateOrderItem(ComputerState.AutoMute, "Automod"),
		new StateOrderItem(ComputerState.Visuals, "Items"),
		new StateOrderItem(ComputerState.Credits),
		new StateOrderItem(ComputerState.Support)
	};

	public string Pointer = "<-";

	public int highestCharacterCount;

	public List<string> FunctionNames = new List<string>();

	public int FunctionsCount;

	[Tooltip("Pages shown at once in the terminals' function (sidebar) text. When set, the pages move down a line and the list scrolls, with the scroll indicators on their own lines above and below the pages (blank when the first/last page is visible), so the text needs room for this + 2 lines. 0 shows every page with no indicator lines.")]
	public int MaxVisibleFunctions;

	[Tooltip("Moving up past the first page goes to the last page and down past the last goes to the first. Off stops at the ends.")]
	public bool LoopFunctionSelection = true;

	public string ScrollUpIndicator = "^";

	public string ScrollDownIndicator = "v";

	private int _functionScrollOffset;

	[Header("Room vars")]
	public string roomToJoin;

	public bool roomFull;

	public bool roomNotAllowed;

	[Header("Mic vars")]
	public string pttType;

	private GorillaSpeakerLoudness speakerLoudness;

	private float micInputTestTimer;

	private float lastMicInputTestTime;

	public float micInputTestTimerThreshold = 10f;

	private const float MicAvailabilityCheckInterval = 1f;

	private float lastMicAvailabilityCheckTime = float.MinValue;

	private bool micPermissionGranted = true;

	private bool micDeviceFound = true;

	[Header("Automute vars")]
	public string autoMuteType;

	[Header("Queue vars")]
	public string currentQueue;

	public bool allowedInCompetitive;

	[Header("Group Vars")]
	public string groupMapJoin;

	public int groupMapJoinIndex;

	public GorillaFriendCollider friendJoinCollider;

	[Header("Troop vars")]
	public string troopName;

	public bool troopQueueActive;

	public string troopToJoin;

	private bool rememberTroopQueueState;

	[Header("Join Triggers")]
	public Dictionary<string, GorillaNetworkJoinTrigger> primaryTriggersByZone = new Dictionary<string, GorillaNetworkJoinTrigger>();

	public string voiceChatOn;

	public string buildDate;

	public string buildCode;

	[Header("Cosmetics")]
	public bool disableParticles;

	public float instrumentVolume;

	[Header("Subs")]
	public bool iobtMode;

	public bool isSubscribed;

	[Header("Credits")]
	public CreditsView creditsView;

	[Header("Handedness")]
	public bool leftHanded;

	[Header("Name State vars")]
	public string savedName;

	public string currentName;

	public TextAsset exactOneWeekFile;

	public TextAsset anywhereOneWeekFile;

	public TextAsset anywhereTwoWeekFile;

	private List<ComputerState> _filteredStates = new List<ComputerState>();

	private List<StateOrderItem> _activeOrderList = new List<StateOrderItem>();

	private Stack<ComputerState> stateStack = new Stack<ComputerState>();

	private ComputerState currentComputerState;

	private ComputerState previousComputerState;

	private int currentStateIndex;

	private int usersBanned;

	private float redValue;

	private float blueValue;

	private float greenValue;

	private int colorCursorLine;

	private string warningConfirmationInputString = string.Empty;

	private bool displaySupport;

	private string[] exactOneWeek;

	private string[] anywhereOneWeek;

	private string[] anywhereTwoWeek;

	private bool nameCheckRateLimited;

	private RedemptionResult redemptionResult;

	private string redemptionCode = string.Empty;

	private bool playerInVirtualStump;

	private string virtualStumpRoomPrepend = "";

	private string virtualStumpRoomModePrefix = "C";

	private WaitForSeconds waitLoadingDotStep = new WaitForSeconds(0.5f);

	private Coroutine LoadingRoutine;

	private List<string> topTroops = new List<string>();

	private bool hasRequestedInitialTroopPopulation;

	private int currentTroopPopulation = -1;

	private List<string> topVstumpMaps = new List<string>();

	private float lastCheckedWifi;

	private float checkIfDisconnectedSeconds = 10f;

	private float checkIfConnectedSeconds = 1f;

	private bool didInitializeGameMode;

	private static int sessionCount = -1;

	private const bool k_debug_shouldResetSessionCount = false;

	private const bool k_debug_shouldResetGameMode = false;

	private const string k_sessionCountKey = "sessionCount";

	internal const GameModeType k_defaultGameMode = GameModeType.SuperInfect;

	internal const GameModeType k_noobGameMode = GameModeType.Infection;

	private float troopPopulationCheckCooldown = 3f;

	private float nextPopulationCheckTime;

	private bool functionListTextDirty = true;

	private int functionListTextIndex = -1;

	private int functionListTextMaxVisible = -1;

	private string generalFailureText;

	private FailureScreen generalFailureScreen;

	public Action OnServerTimeUpdated;

	private static readonly GorillaKeyboardBindings[][] GamesSecretCodes = new GorillaKeyboardBindings[2][]
	{
		new GorillaKeyboardBindings[3]
		{
			GorillaKeyboardBindings.option4,
			GorillaKeyboardBindings.option4,
			GorillaKeyboardBindings.option4
		},
		new GorillaKeyboardBindings[3]
		{
			GorillaKeyboardBindings.option3,
			GorillaKeyboardBindings.option3,
			GorillaKeyboardBindings.option3
		}
	};

	private const char GamesBorderChar = '#';

	private const int GamesWidth = 42;

	private const int GamesRows = 13;

	private readonly int[] _gamesSecretCodeProgress = new int[GamesSecretCodes.Length];

	private readonly string[] _gamesRows = new string[13];

	private readonly List<(int row, int start, int length)> _gamesHighlights = new List<(int, int, int)>();

	private readonly StringBuilder _gamesScreen = new StringBuilder();

	private const string GamesNewTag = "* NEW * ";

	private const float GamesNewTagBlinkInterval = 1f;

	private const float GamesNewTagOnTime = 0.6f;

	private bool _gamesShownNewTag;

	private static readonly Color OptionTextHighlightColor = Color.yellow;

	private static readonly bool optionKeyBodyColorsEnabled = false;

	private static readonly bool functionKeyColorsEnabled = false;

	public static readonly Color FunctionKeyColor = new Color(0.45f, 0.44f, 0.42f, 1f);

	public static readonly Color FunctionKeyTextColor = Color.white;

	private static readonly Color Option1Color = Color.green;

	private static readonly Color Option2Color = Color.cyan;

	private static readonly Color Option3Color = Color.yellow;

	private static readonly Color Option4Color = Color.magenta;

	private static readonly Color TurnSnapColor = Option1Color;

	private static readonly Color TurnSmoothColor = Option2Color;

	private static readonly Color TurnNoTurnColor = Option3Color;

	private static readonly Color MicAllChatColor = Option1Color;

	private static readonly Color MicPushToTalkColor = Option2Color;

	private static readonly Color MicPushToMuteColor = Option3Color;

	private static readonly Color VoiceHumanColor = Option1Color;

	private static readonly Color VoiceMonkeColor = Option2Color;

	private static readonly Color VoiceMuteAllColor = Option4Color;

	private static readonly Color AutomodAggressiveColor = Option1Color;

	private static readonly Color AutomodModerateColor = Option2Color;

	private static readonly Color AutomodOffColor = Option3Color;

	private static readonly Color RoomDisconnectColor = Option1Color;

	private static readonly Color NameNametagsColor = Option1Color;

	private static readonly Color QueueDefaultColor = Option1Color;

	private static readonly Color QueueMinigamesColor = Option2Color;

	private static readonly Color QueueCompetitiveColor = Option3Color;

	private static readonly Color ItemsParticlesOnColor = Option1Color;

	private static readonly Color ItemsParticlesOffColor = Option2Color;

	private static readonly Color ItemsIobtColor = Option3Color;

	private static readonly Color ItemsGoldNameTagColor = Option4Color;

	private static readonly Color TroopQueueColor = Option1Color;

	private static readonly Color TroopDefaultQueueColor = Option2Color;

	private static readonly Color TroopLeaveColor = Option4Color;

	private static readonly Color CrossplayToggleColor = Option1Color;

	private static readonly Dictionary<ComputerState, Dictionary<GorillaKeyboardBindings, Color>> pageKeyLabelColors = new Dictionary<ComputerState, Dictionary<GorillaKeyboardBindings, Color>>
	{
		{
			ComputerState.Turn,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					TurnSnapColor
				},
				{
					GorillaKeyboardBindings.option2,
					TurnSmoothColor
				},
				{
					GorillaKeyboardBindings.option3,
					TurnNoTurnColor
				}
			}
		},
		{
			ComputerState.Mic,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					MicAllChatColor
				},
				{
					GorillaKeyboardBindings.option2,
					MicPushToTalkColor
				},
				{
					GorillaKeyboardBindings.option3,
					MicPushToMuteColor
				}
			}
		},
		{
			ComputerState.Voice,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					VoiceHumanColor
				},
				{
					GorillaKeyboardBindings.option2,
					VoiceMonkeColor
				},
				{
					GorillaKeyboardBindings.option4,
					VoiceMuteAllColor
				}
			}
		},
		{
			ComputerState.AutoMute,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					AutomodAggressiveColor
				},
				{
					GorillaKeyboardBindings.option2,
					AutomodModerateColor
				},
				{
					GorillaKeyboardBindings.option3,
					AutomodOffColor
				}
			}
		},
		{
			ComputerState.Room,
			new Dictionary<GorillaKeyboardBindings, Color> { 
			{
				GorillaKeyboardBindings.option1,
				RoomDisconnectColor
			} }
		},
		{
			ComputerState.Name,
			new Dictionary<GorillaKeyboardBindings, Color> { 
			{
				GorillaKeyboardBindings.option1,
				NameNametagsColor
			} }
		},
		{
			ComputerState.Queue,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					QueueDefaultColor
				},
				{
					GorillaKeyboardBindings.option2,
					QueueMinigamesColor
				},
				{
					GorillaKeyboardBindings.option3,
					QueueCompetitiveColor
				}
			}
		},
		{
			ComputerState.Crossplay,
			new Dictionary<GorillaKeyboardBindings, Color> { 
			{
				GorillaKeyboardBindings.option1,
				CrossplayToggleColor
			} }
		},
		{
			ComputerState.Visuals,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					ItemsParticlesOnColor
				},
				{
					GorillaKeyboardBindings.option2,
					ItemsParticlesOffColor
				},
				{
					GorillaKeyboardBindings.option3,
					ItemsIobtColor
				},
				{
					GorillaKeyboardBindings.option4,
					ItemsGoldNameTagColor
				}
			}
		},
		{
			ComputerState.Troop,
			new Dictionary<GorillaKeyboardBindings, Color>
			{
				{
					GorillaKeyboardBindings.option1,
					TroopQueueColor
				},
				{
					GorillaKeyboardBindings.option2,
					TroopDefaultQueueColor
				},
				{
					GorillaKeyboardBindings.option4,
					TroopLeaveColor
				}
			}
		}
	};

	[OnEnterPlay_SetNull]
	private static Action onKeyLabelColorsChanged;

	private static bool optionTextAndKeyColorsEnabled = true;

	private ComputerState? keyLabelColorsState;

	private bool keyLabelColorsFailed;

	private ulong keyLabelColorsActiveKeys;

	private static readonly Regex sentenceEnd = new Regex("(?<=[.!?。！？])\\s*", RegexOptions.Compiled);

	private static readonly Regex optionNumber = new Regex("((?:(?![\u3040-ゟ一-鿿])\\p{L})+)[\\s\u00a0]?(\\d+)", RegexOptions.Compiled);

	private static readonly string[] numberKeysPhrases = new string[6] { "NUMBER KEYS", "ZIFFERNTASTEN", "NUMMERNTASTEN", "TECLAS NUMÉRICAS", "TOUCHES NUMÉRIQUES", "数字キー" };

	private static readonly string[] enterKeyPhrases = new string[4] { "ENTER", "EINGABE", "ENTRAR", "ENTRÉE" };

	private static readonly string[] volumeRangePhrases = new string[3] { "1-10", "1 BIS 10", "1～10" };

	private static readonly string[] calibrateKeyPhrase = new string[1] { "Q" };

	private static readonly string[] resetKeyPhrase = new string[1] { "DELETE" };

	private static readonly Regex numberedEntry = new Regex("(?<![\\w])(\\d+)\\s?[:)]", RegexOptions.Compiled);

	private static readonly Dictionary<string, string> coloredSentencesCache = new Dictionary<string, string>();

	private const string MAIL_UNAVAILABLE_TITLE_KEY = "MAIL_UNAVAILABLE_TITLE";

	private const string MAIL_UNAVAILABLE_KEY = "MAIL_UNAVAILABLE";

	private const string MAIL_MESSAGE_NUMBER_KEY = "MAIL_MESSAGE_NUMBER";

	private const string MAIL_PAGE_NUMBER_KEY = "MAIL_PAGE_NUMBER";

	private const string MAIL_SENT_KEY = "MAIL_SENT";

	private const string MAIL_SUBJECT_KEY = "MAIL_SUBJECT";

	private const string MAIL_END_KEY = "MAIL_END";

	private const string MAIL_NEXT_HINT_KEY = "MAIL_NEXT_HINT";

	private const string MAIL_PAGE_HINT_KEY = "MAIL_PAGE_HINT";

	private const string MAIL_EXIT_HINT_KEY = "MAIL_EXIT_HINT";

	private const string MAIL_CHECKOUT_IN_PROGRESS_KEY = "MAIL_CHECKOUT_IN_PROGRESS";

	private const string MAIL_CHECKOUT_SUCCESS_KEY = "MAIL_CHECKOUT_SUCCESS";

	private const string MAIL_CHECKOUT_CANCEL_KEY = "MAIL_CHECKOUT_CANCEL";

	private const string MAIL_CHECKOUT_FAIL_KEY = "MAIL_CHECKOUT_FAIL";

	private const string MAIL_CHECKOUT_ALREADY_SUBSCRIBED_KEY = "MAIL_CHECKOUT_ALREADY_SUBSCRIBED";

	private const string MAIL_CHECKOUT_BUSY_KEY = "MAIL_CHECKOUT_BUSY";

	private const string MAIL_CHECKOUT_UNAVAILABLE_KEY = "MAIL_CHECKOUT_UNAVAILABLE";

	private const string MAIL_STEAM_WARNING_TITLE_KEY = "MAIL_STEAM_WARNING_TITLE";

	private const string MAIL_STEAM_WARNING_KEY = "MAIL_STEAM_WARNING";

	private const string MAIL_CONTINUE_HINT_KEY = "MAIL_CONTINUE_HINT";

	private const string MessagesScreenContext = "Messages Screen";

	private const string MailHeader = "BANAN@MAIL =";

	private static readonly string[][] mailHintKeyPhrases = new string[4][]
	{
		new string[1] { "BANANA" },
		new string[1] { "UP/DOWN" },
		new string[1] { "DELETE" },
		new string[1] { "OPTION 1" }
	};

	private static readonly string[] MailEndBanana = new string[8] { "                  *", "                   #*", "                   # #", "                   #  *", "                  #  #", "                 *  #", "                # #", "                #*" };

	private int mailIndex;

	private int mailPage;

	private int mailPageCount = 1;

	private MailCheckoutState mailCheckoutState;

	private FanClubCheckout.Result mailCheckoutResult;

	private bool mailCheckoutResultSeen;

	private readonly List<string> mailContentLines = new List<string>();

	private readonly List<string> mailHintLines = new List<string>();

	private readonly StringBuilder mailScreen = new StringBuilder();

	private const char MailKeepTogetherSpace = '\u001f';

	private static readonly string[] mailSinglePhrase = new string[1];

	private const bool AllowRoomInRankedOnBeta = false;

	private const char SnakeBorderChar = '#';

	private const char SnakeBodyChar = '■';

	private const char SnakePelletChar = 'O';

	private const string SnakePelletString = "O";

	private const char SnakeWallChar = 'X';

	private static readonly Color SnakePelletColor = Color.yellow;

	private static readonly Color SnakeWallColor = Color.red;

	private static readonly string SnakeWallString = "<color=#" + ColorUtility.ToHtmlStringRGB(SnakeWallColor) + ">X</color>";

	private static readonly Color SnakeDeadColor = Color.red;

	private static readonly string SnakeDeadColorTag = "<color=#" + ColorUtility.ToHtmlStringRGB(SnakeDeadColor) + ">";

	private static readonly string[] SnakeBestScorePrefs = new string[2] { "snakeBestScore", "snakeHardBestScore" };

	private static readonly string[] SnakeDifficultyNames = new string[2] { "NORMAL", "HARD" };

	private const int SnakeHardPelletsPerWall = 2;

	private const int SnakeHardDoubleWallScore = 50;

	private const int SnakeWallClearSteps = 5;

	private const float SnakeRestartDelay = 0.5f;

	private const int SnakeColumns = 42;

	[Tooltip("Seconds per snake step at the start of a game")]
	public float SnakeStartStepTime = 0.35f;

	[Tooltip("Each pellet eaten multiplies the step time by this, so the snake speeds up")]
	public float SnakeStepTimeMultiplier = 0.93f;

	[Tooltip("Fastest the snake gets, in seconds per step")]
	public float SnakeMinStepTime = 0.07f;

	[Tooltip("Hard mode starts this many times faster than normal (the start step time is divided by this)")]
	public float SnakeHardStartSpeedMultiplier = 1.5f;

	[Tooltip("Hard mode's step time multiplier per pellet eaten. Lower than the normal one, so it speeds up faster")]
	public float SnakeHardStepTimeMultiplier = 0.91f;

	[Tooltip("Fastest the snake gets in hard mode, in seconds per step. Lower than the normal one, so hard mode's top speed is higher")]
	public float SnakeHardMinStepTime = 0.06f;

	private static readonly int[] SnakeWinScores = new int[2] { 400, 200 };

	private const string SnakeGameOverText = "GAME OVER";

	private const string SnakeWinText = "CONGRATULATIONS, YOU WIN!";

	[Tooltip("Line height of the Snake screen, as a percent of the font's normal line height. Lower packs the rows closer together, so the snake's cells look more square")]
	[Range(10f, 100f)]
	public int SnakeLineHeightPercent = 70;

	[Tooltip("The computer screen text's Line Spacing (TextMeshPro), which is added to every line on top of the line height. Used to work out how tall the Snake rows are, so vertical moves match horizontal ones")]
	public float SnakeScreenLineSpacing = 39.5f;

	private SnakeGameState _snakeGameState;

	private bool _snakeHardMode;

	private readonly List<Vector2Int> _snakeBody = new List<Vector2Int>();

	private Vector2Int _snakePellet;

	private Vector2Int _snakeDirection;

	private bool _snakePelletShown;

	private readonly HashSet<Vector2Int> _snakeWalls = new HashSet<Vector2Int>();

	private Vector2Int _snakeLastStepDirection;

	private int _snakeScore;

	private readonly int[] _snakeBestScores = new int[2] { -1, -1 };

	private readonly int[] _snakeLastScores = new int[2];

	private bool _snakeNewBestScore;

	[Header("Snake Sounds")]
	[Tooltip("Snake opens (the secret code is entered)")]
	public AudioClip SnakeOpenClip;

	[Tooltip("The snake starts moving")]
	public AudioClip SnakeStartClip;

	[Tooltip("The snake eats a pellet")]
	public AudioClip SnakeEatClip;

	[Tooltip("The snake hits a wall or itself")]
	public AudioClip SnakeCrashClip;

	[Tooltip("Game over, played after the crash sound")]
	public AudioClip SnakeGameOverClip;

	[Tooltip("Game over with a new best score, played after the crash sound instead of the game over sound")]
	public AudioClip SnakeNewBestClip;

	[Range(0f, 1f)]
	public float SnakeSoundVolume = 0.5f;

	private AudioSource _snakeAudioSource;

	private Coroutine _snakeGameOverSoundRoutine;

	private static readonly string[] SnakeTitle = new string[5] { " ____  _   _ _____ _  __", "/ ___|| \\ | | ____| |/ /", "\\___ \\|  \\| |  _| | ' / ", " ___) | |\\  | |___| . \\ ", "|____/|_| \\_|_____|_|\\_\\" };

	private const string SnakeVersionText = "V1.1";

	private static readonly string[] SnakeDifficultyLines = new string[2] { "PRESS 1 FOR NORMAL", "PRESS 2 FOR HARD  " };

	private const int SnakeDifficultyNumberIndex = 6;

	private const string SnakeStartText = "PRESS WASD TO START";

	private const string SnakeNewBestText = "NEW HIGH SCORE";

	[Tooltip("Seconds NEW HIGH SCORE shows for, then hides for, while it blinks on the game over screen")]
	public float SnakeNewBestBlinkTime = 0.5f;

	private bool _shownSnakeNewBest;

	[Tooltip("Seconds the dead snake shows red for, then its normal color for, while it blinks on the game over screen")]
	public float SnakeDeadBlinkTime = 0.5f;

	private float _snakeGameOverTime;

	private bool _shownSnakeDeadRed;

	private bool _snakeCrashed;

	private bool _snakeWon;

	private float _snakeGameStartTime;

	private float _snakeGameDuration;

	private readonly List<(int row, int start, int length)> _snakeHighlights = new List<(int, int, int)>();

	private float _snakeStepTime;

	private float _snakeLastStepTime;

	private readonly StringBuilder _snakeScreen = new StringBuilder();

	private char[,] _snakeGrid;

	private int _snakeRows = 13;

	private float _snakeVerticalStepScale = 1f;

	private static readonly string[] StartupFace = new string[8] { "           _______            ", "          /       \\           ", "         /  _____  \\          ", "        / / _   _ \\ \\         ", "       [ | (O) (O) | ]        ", "        | \\  . .  / |         ", " _______|  | _._ |  |_______  ", "/        \\  \\___/  /        \\ " };

	private const int StartupFaceEyesLine = 4;

	private const string StartupFaceEyesCentre = "       [ | (O) (O) | ]        ";

	private const string StartupFaceEyesLeft = "       [ |(O) (O)  | ]        ";

	private const string StartupFaceEyesRight = "       [ |  (O) (O)| ]        ";

	private const string StartupFaceEyesFailed = "       [ | (X) (X) | ]        ";

	private static readonly string[] StartupFaceLookCycle = new string[4] { "       [ |(O) (O)  | ]        ", "       [ | (O) (O) | ]        ", "       [ |  (O) (O)| ]        ", "       [ | (O) (O) | ]        " };

	[Tooltip("Seconds each eye position shows for on the start screen's monkey face")]
	public float startupFaceFrameTime = 1.5f;

	[Tooltip("Seconds the start screen's monkey looks straight ahead after each look around")]
	public float startupFacePauseTime = 3f;

	private int shownStartupFaceFrame = -1;

	private static readonly char[] StartupFaceRareEyes = new char[3] { '@', '$', '^' };

	[Tooltip("Chance (0-1) of each rare eye (@, $, ^) on the start screen's monkey, rolled once per look cycle")]
	public float startupFaceRareEyeChance = 0.05f;

	private int startupFaceEyeCycle = -1;

	private char startupFaceEye = 'O';

	[Tooltip("Art the start screen can show instead of the monkey face. Make and add more with Internal Tools/UI/Startup Screen Art Importer")]
	public List<StartupScreenArt> startupArts = new List<StartupScreenArt>();

	[Tooltip("Chance (0-1) that the start screen shows a random piece of year-round art (from startupArts) instead of the monkey face, rolled each time the start screen comes up. Seasonal art (e.g. the holidays') always shows during its dates instead")]
	public float startupArtChance = 0.5f;

	[Tooltip("Editor only: always show this art (its index in startupArts) whatever the date and chance. -1 for off")]
	public int startupArtTest = -1;

	private StartupScreenArt startupArt;

	private bool startupArtPicked;

	private int shownStartupArtFrame = -1;

	private readonly List<StartupScreenArt> startupArtChoices = new List<StartupScreenArt>();

	[Tooltip("Seconds between flashes of the start screen's press-key line")]
	public float startupPressKeyFlashInterval = 3f;

	[Tooltip("Seconds the start screen's press-key line is hidden for on each flash")]
	public float startupPressKeyFlashOffTime = 0.5f;

	private bool shownStartupPressKey;

	[Tooltip("Seconds without a key press before the computer goes back to the start screen")]
	public float startupScreensaverTime = 120f;

	private float lastKeyPressTime;

	private const int BorderedScreenWidth = 44;

	private const int BorderedScreenHeight = 15;

	private static readonly string[] StartupDateTimeFormats = new string[2] { "MM-dd HH:mm", "HH:mm" };

	private const string StartupPlayersSeparator = " ";

	private const string STARTUP_ROOM_IN_PUBLIC_KEY = "STARTUP_ROOM_IN_PUBLIC";

	private const string STARTUP_ROOM_IN_PRIVATE_KEY = "STARTUP_ROOM_IN_PRIVATE";

	private const string STARTUP_ART_BY_KEY = "STARTUP_ART_BY";

	private const string STARTUP_NEXT_ART_KEY = "STARTUP_NEXT_ART";

	private bool startupShowRoomCode;

	private static readonly string[] FailureArtDisconnected = new string[5] { "       .---.             .---.", "       |   |===       ===|   |", "-------|   |             |   |-------", "       |   |===       ===|   |", "       '---'             '---'" };

	private readonly StringBuilder borderedScreen = new StringBuilder();

	private int borderedLineCount;

	private static readonly Dictionary<string, string> SupportPlatformKeys = new Dictionary<string, string>
	{
		{ "OCULUS PC", "PLATFORM_OCULUS_PC" },
		{ "STEAM", "PLATFORM_STEAM" },
		{ "PSVR", "PLATFORM_PSVR" },
		{ "PICO", "PLATFORM_PICO" },
		{ "QUEST", "PLATFORM_QUEST" }
	};

	private const string VISUALS_SCREEN_GOLD_NAME_TAG_KEY = "VISUALS_SCREEN_GOLD_NAME_TAG";

	private const float InstrumentVolumeKeyScale = 50f;

	private const float InstrumentVolumeDefaultKey = 5f;

	private const float InstrumentVolumeMaxKey = 9f;

	private const float InstrumentVolumeAtDefaultKey = 0.7f;

	private static readonly float InstrumentVolumeCurvePower = Mathf.Log(1.4285715f) / Mathf.Log(1.8f);

	private const string VOICE_CHAT_SCREEN_MUTE_ALL_KEY = "VOICE_CHAT_SCREEN_MUTE_ALL";

	private const string ENABLED_COLOR = "#85ffa5";

	private const string DISABLED_COLOR = "\"RED\"";

	private const string FAMILY_PORTAL_URL = "k-id.com/code";

	private float _updateAttemptCooldown = 15f;

	private float _nextUpdateAttemptTime;

	private bool _waitingForUpdatedSession;

	private EKidScreenState _currentScreenState = EKidScreenState.Show_OTP;

	private string[] _interestedPermissionNames = new string[3] { "custom-username", "voice-chat", "join-groups" };

	private const string LANG_SCREEN_TITLE_KEY = "LANG_SCREEN_TITLE";

	private const string LANG_SCREEN_INSTRUCTIONS_KEY = "LANG_SCREEN_INSTRUCTIONS";

	private const string LANG_SCREEN_CURRENT_LANGUAGE_KEY = "LANG_SCREEN_CURRENT_LANGUAGE";

	private StringBuilder _languagesDisplaySB = new StringBuilder();

	private Locale _previousLocalisationSetting;

	private static readonly Dictionary<string, string> localisedTextCache = new Dictionary<string, string>();

	[OnEnterPlay_SetNull]
	private static Locale localisedTextCacheLocale;

	private int BananaWarsBananasHeld
	{
		get
		{
			int num = 0;
			int[] bananaWarsHeld = _bananaWarsHeld;
			foreach (int num2 in bananaWarsHeld)
			{
				num += num2;
			}
			return num;
		}
	}

	private int BananaWarsFreeSpace => _bananaWarsSpace - BananaWarsBananasHeld;

	public bool CrossplayEnabled
	{
		get
		{
			if (CrossplayAlwaysOn)
			{
				return true;
			}
			bool valueOrDefault = crossplayEnabled == true;
			if (!crossplayEnabled.HasValue)
			{
				valueOrDefault = LoadCrossplayEnabled();
				crossplayEnabled = valueOrDefault;
			}
			return crossplayEnabled.Value;
		}
	}

	public string versionMismatch => _versionMismatchText.Value;

	public string unableToConnect => _unableToConnectText.Value;

	public string[] allowedMapsToJoin { get; set; }

	public string version { get; private set; }

	public string VStumpRoomPrepend => virtualStumpRoomPrepend;

	public string VStumpRoomFullPrepend => virtualStumpRoomModePrefix + virtualStumpRoomPrepend;

	public ComputerState currentState
	{
		get
		{
			stateStack.TryPeek(out var result);
			return result;
		}
	}

	public string NameTagPlayerPref
	{
		get
		{
			if (PlayFabAuthenticator.instance == null)
			{
				Debug.LogError("Trying to access PlayFab Authenticator Instance, but it is null. Will use a shared key for the nametag instead");
				return "nameTagsOn";
			}
			return "nameTagsOn-" + PlayFabAuthenticator.instance.GetPlayFabPlayerId();
		}
	}

	public bool NametagsEnabled { get; private set; }

	public RedemptionResult RedemptionStatus
	{
		get
		{
			return redemptionResult;
		}
		set
		{
			redemptionResult = value;
			UpdateScreen();
		}
	}

	public string RedemptionCode
	{
		get
		{
			return redemptionCode;
		}
		set
		{
			redemptionCode = value;
		}
	}

	public DateTimeOffset? RedemptionRestrictionTime { get; set; }

	public static bool OptionTextAndKeyColorsEnabled
	{
		get
		{
			return optionTextAndKeyColorsEnabled;
		}
		set
		{
			if (optionTextAndKeyColorsEnabled != value)
			{
				optionTextAndKeyColorsEnabled = value;
				onKeyLabelColorsChanged?.Invoke();
			}
		}
	}

	private static bool ShowsMailSteamWarning => true;

	private bool IsRoomLimitedInRanked => limitOnlineScreens;

	private int SnakeDifficulty
	{
		get
		{
			if (!_snakeHardMode)
			{
				return 0;
			}
			return 1;
		}
	}

	private bool CanCycleStartupArt
	{
		get
		{
			if (currentState == ComputerState.Startup && !screenText.IsFailed && !internetFailure)
			{
				return startupArtChoices.Count > 1;
			}
			return false;
		}
	}

	public bool IsScreenTextFullScreen
	{
		get
		{
			if (currentState != ComputerState.Startup && currentState != ComputerState.Snake && currentState != ComputerState.Messages && currentState != ComputerState.BananaWars && currentState != ComputerState.Games)
			{
				return screenText.IsFailed;
			}
			return true;
		}
	}

	public static float InstrumentVolumeScale
	{
		get
		{
			if (instance == null)
			{
				return 0.7f;
			}
			float num = Mathf.Clamp(instance.instrumentVolume * 50f, 0f, 9f);
			if (num <= 0f)
			{
				return 0f;
			}
			return Mathf.Clamp01(0.7f * Mathf.Pow(num / 5f, InstrumentVolumeCurvePower));
		}
	}

	private void InitializeAutoMuteState()
	{
		switch (PlayerPrefs.GetInt("autoMute", 1))
		{
		case 0:
			autoMuteType = "OFF";
			break;
		case 1:
			autoMuteType = "MODERATE";
			break;
		case 2:
			autoMuteType = "AGGRESSIVE";
			break;
		}
	}

	private void ProcessAutoMuteState(GorillaKeyboardBindings buttonPressed)
	{
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			autoMuteType = "AGGRESSIVE";
			PlayerPrefs.SetInt("autoMute", 2);
			PlayerPrefs.Save();
			RigContainer.RefreshAllRigVoices();
			break;
		case GorillaKeyboardBindings.option2:
			autoMuteType = "MODERATE";
			PlayerPrefs.SetInt("autoMute", 1);
			PlayerPrefs.Save();
			RigContainer.RefreshAllRigVoices();
			break;
		case GorillaKeyboardBindings.option3:
			autoMuteType = "OFF";
			PlayerPrefs.SetInt("autoMute", 0);
			PlayerPrefs.Save();
			RigContainer.RefreshAllRigVoices();
			break;
		}
		UpdateScreen();
	}

	private void AutomuteScreen()
	{
		string fallback = "AUTOMOD AUTOMATICALLY MUTES PLAYERS WHEN THEY JOIN YOUR ROOM IF A LOT OF OTHER PLAYERS HAVE MUTED THEM";
		string localisedText = GetLocalisedText("AUTOMOD_SCREEN_INTRO", fallback, "Automute Screen");
		screenText.Set(localisedText);
		fallback = "\nPRESS OPTION 1 FOR AGGRESSIVE MUTING\nPRESS OPTION 2 FOR MODERATE MUTING\nPRESS OPTION 3 TO TURN AUTOMOD OFF";
		localisedText = GetLocalisedText("AUTOMOD_SCREEN_OPTIONS", fallback, "Automute Screen");
		TryColorSentences(localisedText, out var colored, AutomodAggressiveColor, AutomodModerateColor, AutomodOffColor);
		screenText.Append(colored);
		fallback = "\n\nCURRENT AUTOMOD LEVEL: ";
		localisedText = GetLocalisedText("AUTOMOD_SCREEN_CURRENT", fallback, "Automute Screen");
		screenText.Append(localisedText.TrailingSpace());
		string key = "AUTOMOD_OFF";
		switch (autoMuteType)
		{
		case "OFF":
			key = "AUTOMOD_OFF";
			break;
		case "MODERATE":
			key = "AUTOMOD_MODERATE";
			break;
		case "AGGRESSIVE":
			key = "AUTOMOD_AGGRESSIVE";
			break;
		}
		localisedText = GetLocalisedText(key, autoMuteType, "Automute Screen");
		screenText.Append(localisedText);
	}

	private static float[] BananaWarsPriceScale(float golden = 1f, float blueJava = 1f, float red = 1f, float grosMichael = 1f, float cavendish = 1f, float green = 1f)
	{
		return new float[6] { golden, blueJava, red, grosMichael, cavendish, green };
	}

	private static string GetBananaWarsScoreTitle(int score)
	{
		(int, string)[] bananaWarsScoreTitles = BananaWarsScoreTitles;
		for (int i = 0; i < bananaWarsScoreTitles.Length; i++)
		{
			var (num, result) = bananaWarsScoreTitles[i];
			if (score >= num)
			{
				return result;
			}
		}
		return BananaWarsScoreTitles[BananaWarsScoreTitles.Length - 1].Title;
	}

	private static string[] GetBananaWarsScoreTitleTable()
	{
		string[] array = new string[BananaWarsScoreTitles.Length + 1];
		array[0] = string.Format(CultureInfo.InvariantCulture, "{0,-8}{1}", "SCORE", "TITLE");
		int num = 100;
		for (int i = 0; i < BananaWarsScoreTitles.Length; i++)
		{
			(int MinScore, string Title) tuple = BananaWarsScoreTitles[i];
			int item = tuple.MinScore;
			string item2 = tuple.Title;
			string arg = ((item == num) ? item.ToString(CultureInfo.InvariantCulture) : (item + "-" + num));
			array[i + 1] = string.Format(CultureInfo.InvariantCulture, "{0,-8}{1}", arg, item2);
			num = item - 1;
		}
		return array;
	}

	private void OpenBananaWars()
	{
		if (_bananaWarsBestScore < 0)
		{
			_bananaWarsBestScore = PlayerPrefs.GetInt("bananaWarsBestScore", 0);
		}
		LoadBananaWarsGame();
		ShowBananaWarsTitle();
		SwitchState(ComputerState.BananaWars);
		PlayBananaWarsSound(BananaWarsOpenClip);
	}

	private void ShowBananaWarsTitle()
	{
		if (_bananaWarsInGame)
		{
			BananaWarsPage bananaWarsPage = ((_bananaWarsPage == BananaWarsPage.Help) ? _bananaWarsHelpReturn : _bananaWarsPage);
			if (bananaWarsPage != BananaWarsPage.Title && bananaWarsPage != BananaWarsPage.HighScores && bananaWarsPage != BananaWarsPage.Help && bananaWarsPage != BananaWarsPage.ConfirmNewGame)
			{
				_bananaWarsResumePage = bananaWarsPage;
			}
		}
		_bananaWarsPage = BananaWarsPage.Title;
	}

	private void PlayBananaWarsSound(AudioClip clip)
	{
		PlayComputerGameSound(clip, BananaWarsSoundVolume);
	}

	private void PlayBananaWarsArrivalSound()
	{
		switch (_bananaWarsPage)
		{
		case BananaWarsPage.Chase:
			PlayBananaWarsSound(BananaWarsChaseClip);
			break;
		case BananaWarsPage.Message:
		case BananaWarsPage.Question:
			PlayBananaWarsSound(BananaWarsEventClip);
			break;
		default:
			PlayBananaWarsSound(BananaWarsJetClip);
			break;
		}
	}

	private void ExitBananaWars()
	{
		_bananaWarsStatus = string.Empty;
		SwitchState(ComputerState.Games);
	}

	private void StartBananaWarsGame()
	{
		_bananaWarsInGame = true;
		_bananaWarsDay = 1;
		_bananaWarsLocation = 0;
		_bananaWarsCash = 2000L;
		_bananaWarsBank = 0L;
		_bananaWarsDebt = 5000L;
		_bananaWarsSpace = 100;
		_bananaWarsSlingshots = 0;
		_bananaWarsDamage = 0;
		_bananaWarsStatus = string.Empty;
		for (int i = 0; i < _bananaWarsHeld.Length; i++)
		{
			_bananaWarsHeld[i] = 0;
		}
		_bananaWarsForecastReady = false;
		ArriveBananaWars();
		PlayBananaWarsSound(BananaWarsStartClip);
	}

	private void ArriveBananaWars()
	{
		_bananaWarsPrices[0] = UnityEngine.Random.Range(16000, 28001);
		_bananaWarsPrices[1] = UnityEngine.Random.Range(5000, 12001);
		_bananaWarsPrices[2] = UnityEngine.Random.Range(10, 45) * 100;
		_bananaWarsPrices[3] = UnityEngine.Random.Range(33, 76) * 10;
		_bananaWarsPrices[4] = UnityEngine.Random.Range(7, 23) * 10;
		_bananaWarsPrices[5] = UnityEngine.Random.Range(1, 6) * 10;
		float[] priceScale = BananaWarsAreas[_bananaWarsLocation].PriceScale;
		for (int i = 0; i < _bananaWarsPrices.Length; i++)
		{
			_bananaWarsPrices[i] = Math.Max(1L, (long)Math.Round((double)_bananaWarsPrices[i] * (double)priceScale[i]));
		}
		_bananaWarsPage = BananaWarsPage.Market;
		string text = BananaWarsLocations[_bananaWarsLocation];
		int num = (_bananaWarsForecastReady ? _bananaWarsForecast[_bananaWarsLocation] : RollBananaWarsEvent(_bananaWarsLocation));
		for (int j = 0; j < _bananaWarsForecast.Length; j++)
		{
			_bananaWarsForecast[j] = RollBananaWarsEvent(j);
			_bananaWarsRumor[j] = ((UnityEngine.Random.value < 0.7f) ? _bananaWarsForecast[j] : RollBananaWarsEvent(j));
		}
		_bananaWarsForecastReady = true;
		switch (num)
		{
		case 1:
			_bananaWarsPrices[5] = 20L;
			ShowBananaWarsMessage("RIVAL MONKES ARE SELLING CHEAP GREEN BANANAS!");
			break;
		case 2:
			_bananaWarsPrices[3] = 120L;
			ShowBananaWarsMessage("GROS MICHAEL PRICES HAVE BOTTOMED OUT!");
			break;
		case 3:
			_bananaWarsPrices[1] = UnityEngine.Random.Range(850, 2000);
			ShowBananaWarsMessage("OFFICER PEEL IS SELLING OFF THE BLUE JAVA HE TOOK LAST WEEK!");
			break;
		case 4:
		case 5:
			_bananaWarsPrices[1] = UnityEngine.Random.Range(18000, 43000);
			ShowBananaWarsMessage("COLLECTORS ARE BUYING BLUE JAVA AT CRAZY PRICES!");
			break;
		case 6:
		case 7:
			_bananaWarsPrices[0] = UnityEngine.Random.Range(80000, 140000);
			ShowBananaWarsMessage("THERE'S A GOLDEN BANANA SHORTAGE! PRICES ARE OUTRAGEOUS!");
			break;
		case 8:
			if (_bananaWarsCash >= 3)
			{
				_bananaWarsCash = _bananaWarsCash / 3 * 2;
				ShowBananaWarsMessage("A SNEAKY MONKE GRABBED SOME OF YOUR CASH IN THE " + text + "!");
			}
			break;
		case 9:
		case 10:
		case 11:
			if (BananaWarsBananasHeld >= 50)
			{
				StartBananaWarsChase(BananaWarsChaseSizes[UnityEngine.Random.Range(0, BananaWarsChaseSizes.Length)]);
			}
			break;
		case 12:
		case 13:
			if (_bananaWarsCash >= 500 && BananaWarsFreeSpace >= 5)
			{
				string text2 = BananaWarsSlingshotNames[UnityEngine.Random.Range(0, BananaWarsSlingshotNames.Length)];
				ShowBananaWarsQuestion(BananaWarsQuestion.Slingshot, "WILL YOU BUY A " + text2 + " FOR " + FormatBananaWarsMoney(400L) + "? IT TAKES UP " + 5 + " BACKPACK SPACES.");
			}
			break;
		case 14:
			ShowBananaWarsQuestion(BananaWarsQuestion.GlowingBanana, "THERE'S A STRANGE GLOWING BANANA HERE THAT SMELLS REALLY GOOD! WILL YOU EAT IT?");
			break;
		case 15:
			if (_bananaWarsCash >= 300)
			{
				ShowBananaWarsQuestion(BananaWarsQuestion.Backpack, "WILL YOU BUY A BIGGER BACKPACK WITH MORE POCKETS FOR " + FormatBananaWarsMoney(200L) + "?");
			}
			break;
		case 16:
			if (BananaWarsFreeSpace >= 8)
			{
				int num2 = UnityEngine.Random.Range(0, BananaWarsBananas.Length);
				int num3 = Mathf.Min(UnityEngine.Random.Range(1, 8), BananaWarsFreeSpace);
				_bananaWarsHeld[num2] += num3;
				ShowBananaWarsMessage("YOU FOUND " + num3 + " " + BananaWarsBananas[num2] + " BANANAS IN AN OLD CRATE IN THE " + text + "!");
			}
			break;
		case 17:
			_bananaWarsPrices[2] = UnityEngine.Random.Range(250, 800);
			ShowBananaWarsMessage("THE MARKET IS FLOODED WITH CHEAP HOMEGROWN RED BANANAS!");
			break;
		}
		SaveBananaWarsGame();
	}

	private void SaveBananaWarsGame()
	{
		BananaWarsSave obj = new BananaWarsSave
		{
			Version = 1,
			Day = _bananaWarsDay,
			Location = _bananaWarsLocation,
			Cash = _bananaWarsCash,
			Bank = _bananaWarsBank,
			Debt = _bananaWarsDebt,
			Space = _bananaWarsSpace,
			Slingshots = _bananaWarsSlingshots,
			Damage = _bananaWarsDamage,
			Prices = (long[])_bananaWarsPrices.Clone(),
			Held = (int[])_bananaWarsHeld.Clone(),
			ForecastReady = _bananaWarsForecastReady,
			Forecast = (int[])_bananaWarsForecast.Clone(),
			Rumor = (int[])_bananaWarsRumor.Clone(),
			Page = _bananaWarsPage.ToString(),
			AfterMessage = _bananaWarsAfterMessage.ToString(),
			Question = _bananaWarsQuestion.ToString(),
			Message = _bananaWarsMessage,
			Officers = _bananaWarsOfficers,
			ChaseIntro = _bananaWarsChaseIntro,
			ChaseResult = _bananaWarsChaseResult
		};
		PlayerPrefs.SetString("bananaWarsSave", JsonUtility.ToJson(obj));
		PlayerPrefs.Save();
	}

	private static void DeleteBananaWarsSave()
	{
		PlayerPrefs.DeleteKey("bananaWarsSave");
		PlayerPrefs.Save();
	}

	private void LoadBananaWarsGame()
	{
		if (_bananaWarsSaveLoaded)
		{
			return;
		}
		_bananaWarsSaveLoaded = true;
		if (_bananaWarsInGame)
		{
			return;
		}
		string text = PlayerPrefs.GetString("bananaWarsSave", string.Empty);
		if (text.Length != 0)
		{
			BananaWarsSave bananaWarsSave = null;
			try
			{
				bananaWarsSave = JsonUtility.FromJson<BananaWarsSave>(text);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("GorillaComputer :: LoadBananaWarsGame :: Couldn't read the saved game: " + ex.Message);
			}
			int num = BananaWarsLocations.Length;
			int num2 = BananaWarsBananas.Length;
			if (bananaWarsSave == null || bananaWarsSave.Version != 1 || bananaWarsSave.Day < 1 || bananaWarsSave.Day > 30 || bananaWarsSave.Location < 0 || bananaWarsSave.Location >= num || bananaWarsSave.Prices == null || bananaWarsSave.Prices.Length != num2 || bananaWarsSave.Held == null || bananaWarsSave.Held.Length != num2 || bananaWarsSave.Forecast == null || bananaWarsSave.Forecast.Length != num || bananaWarsSave.Rumor == null || bananaWarsSave.Rumor.Length != num || !Enum.TryParse<BananaWarsPage>(bananaWarsSave.Page, out var result) || !Enum.TryParse<BananaWarsPage>(bananaWarsSave.AfterMessage, out var result2) || !Enum.TryParse<BananaWarsQuestion>(bananaWarsSave.Question, out var result3) || (result != BananaWarsPage.Market && result != BananaWarsPage.Message && result != BananaWarsPage.Question && result != BananaWarsPage.Chase))
			{
				DeleteBananaWarsSave();
				return;
			}
			_bananaWarsInGame = true;
			_bananaWarsDay = bananaWarsSave.Day;
			_bananaWarsLocation = bananaWarsSave.Location;
			_bananaWarsCash = bananaWarsSave.Cash;
			_bananaWarsBank = bananaWarsSave.Bank;
			_bananaWarsDebt = bananaWarsSave.Debt;
			_bananaWarsSpace = bananaWarsSave.Space;
			_bananaWarsSlingshots = bananaWarsSave.Slingshots;
			_bananaWarsDamage = bananaWarsSave.Damage;
			bananaWarsSave.Prices.CopyTo(_bananaWarsPrices, 0);
			bananaWarsSave.Held.CopyTo(_bananaWarsHeld, 0);
			_bananaWarsForecastReady = bananaWarsSave.ForecastReady;
			bananaWarsSave.Forecast.CopyTo(_bananaWarsForecast, 0);
			bananaWarsSave.Rumor.CopyTo(_bananaWarsRumor, 0);
			_bananaWarsPage = result;
			_bananaWarsAfterMessage = result2;
			_bananaWarsQuestion = result3;
			_bananaWarsMessage = bananaWarsSave.Message ?? string.Empty;
			_bananaWarsOfficers = bananaWarsSave.Officers;
			_bananaWarsChaseIntro = bananaWarsSave.ChaseIntro ?? string.Empty;
			_bananaWarsChaseResult = bananaWarsSave.ChaseResult ?? string.Empty;
			_bananaWarsStatus = string.Empty;
		}
	}

	private static int RollBananaWarsEvent(int location)
	{
		BananaWarsArea bananaWarsArea = BananaWarsAreas[location];
		float num = 0f;
		BananaWarsEvent[] bananaWarsEventByRoll = BananaWarsEventByRoll;
		foreach (BananaWarsEvent e in bananaWarsEventByRoll)
		{
			num += bananaWarsArea.EventWeight(e);
		}
		float num2 = UnityEngine.Random.value * num;
		for (int j = 0; j < BananaWarsEventByRoll.Length; j++)
		{
			num2 -= bananaWarsArea.EventWeight(BananaWarsEventByRoll[j]);
			if (num2 < 0f)
			{
				return j;
			}
		}
		return BananaWarsEventByRoll.Length - 1;
	}

	private static string GetBananaWarsEventName(int roll)
	{
		switch (roll)
		{
		case 1:
			return "CHEAP GREEN";
		case 2:
			return "CHEAP GROS MICHAEL";
		case 3:
			return "CHEAP BLUE JAVA";
		case 4:
		case 5:
			return "BLUE JAVA SELLS HIGH";
		case 6:
		case 7:
			return "GOLDEN SELLS HIGH";
		case 8:
			return "PICKPOCKETS";
		case 9:
		case 10:
		case 11:
			return "OFFICERS (" + 50 + "+ BANANAS)";
		case 12:
		case 13:
			return "SLINGSHOT FOR SALE";
		case 14:
			return "GLOWING BANANA";
		case 15:
			return "BACKPACK FOR SALE";
		case 16:
			return "BANANA CRATE";
		case 17:
			return "CHEAP RED";
		default:
			return string.Empty;
		}
	}

	private void ShowBananaWarsMessage(string message, BananaWarsPage after = BananaWarsPage.Market)
	{
		_bananaWarsMessage = message;
		_bananaWarsAfterMessage = after;
		_bananaWarsPage = BananaWarsPage.Message;
	}

	private void ShowBananaWarsQuestion(BananaWarsQuestion question, string message)
	{
		_bananaWarsQuestion = question;
		_bananaWarsMessage = message;
		_bananaWarsPage = BananaWarsPage.Question;
	}

	private void JetBananaWars(int location)
	{
		if (location == _bananaWarsLocation)
		{
			_bananaWarsStatus = "YOU'RE ALREADY IN THE " + BananaWarsLocations[location] + "!";
			_bananaWarsPage = BananaWarsPage.Market;
			return;
		}
		_bananaWarsDay++;
		_bananaWarsDebt = (long)((double)_bananaWarsDebt * 1.1);
		_bananaWarsBank = (long)((double)_bananaWarsBank * 1.06);
		_bananaWarsLocation = location;
		if (_bananaWarsDay > 30)
		{
			EndBananaWarsGame("TIME'S UP! YOUR " + 30 + " DAYS ARE OVER.");
			return;
		}
		ArriveBananaWars();
		PlayBananaWarsArrivalSound();
	}

	private void StartBananaWarsChase(int officers)
	{
		_bananaWarsOfficers = officers;
		int num = officers - 1;
		_bananaWarsChaseIntro = "OFFICER PEEL AND " + num + ((num == 1) ? " DEPUTY" : " DEPUTIES") + " ARE CHASING YOU!";
		_bananaWarsChaseResult = string.Empty;
		_bananaWarsPage = BananaWarsPage.Chase;
	}

	private void RunFromBananaWarsChase()
	{
		if (UnityEngine.Random.value < 0.5f)
		{
			ShowBananaWarsMessage("YOU LOST THEM IN THE " + BananaWarsLocations[_bananaWarsLocation] + "!");
			PlayBananaWarsSound(BananaWarsJetClip);
		}
		else
		{
			_bananaWarsChaseResult = "YOU CAN'T SHAKE THEM!";
			BananaWarsChaseShootBack();
		}
	}

	private void FightBananaWarsChase()
	{
		if (_bananaWarsSlingshots == 0)
		{
			_bananaWarsChaseResult = "YOU DON'T HAVE ANY SLINGSHOTS! YOU HAVE TO RUN!";
			PlayBananaWarsSound(BananaWarsErrorClip);
			return;
		}
		if (UnityEngine.Random.value >= 0.5f)
		{
			_bananaWarsChaseResult = "YOU MISSED!";
			BananaWarsChaseShootBack();
			return;
		}
		_bananaWarsOfficers--;
		if (_bananaWarsOfficers > 0)
		{
			_bananaWarsChaseResult = "YOU TAGGED ONE!";
			if (!BananaWarsChaseShootBack())
			{
				PlayBananaWarsSound(BananaWarsTagClip);
			}
			return;
		}
		long num = UnityEngine.Random.Range(750, 2000);
		_bananaWarsCash += num;
		string text = "YOU TAGGED ALL OF THEM! YOU FOUND " + FormatBananaWarsMoney(num) + " THEY DROPPED.";
		PlayBananaWarsSound(BananaWarsTagClip);
		if (_bananaWarsDamage > 0 && _bananaWarsCash >= 1200)
		{
			ShowBananaWarsQuestion(BananaWarsQuestion.Bandage, text + " WILL YOU PAY " + FormatBananaWarsMoney(1000L) + " TO GET PATCHED UP?");
		}
		else
		{
			ShowBananaWarsMessage(text);
		}
	}

	private bool BananaWarsChaseShootBack()
	{
		if (UnityEngine.Random.value < 0.5f)
		{
			_bananaWarsChaseResult += " THEY MISSED!";
			return false;
		}
		_bananaWarsDamage += 3;
		_bananaWarsChaseResult += " YOU'VE BEEN HIT!";
		if (_bananaWarsDamage >= 50)
		{
			EndBananaWarsGame("YOU TOOK TOO MANY HITS AND GOT TAGGED OUT!");
		}
		else
		{
			PlayBananaWarsSound(BananaWarsHitClip);
		}
		return true;
	}

	private void AnswerBananaWarsQuestion(bool yes)
	{
		_bananaWarsPage = BananaWarsPage.Market;
		if (yes)
		{
			if (_bananaWarsQuestion != BananaWarsQuestion.GlowingBanana)
			{
				PlayBananaWarsSound(BananaWarsBuyClip);
			}
			switch (_bananaWarsQuestion)
			{
			case BananaWarsQuestion.Slingshot:
				_bananaWarsCash -= 400L;
				_bananaWarsSlingshots++;
				_bananaWarsSpace -= 5;
				break;
			case BananaWarsQuestion.Backpack:
				_bananaWarsCash -= 200L;
				_bananaWarsSpace += 10;
				break;
			case BananaWarsQuestion.GlowingBanana:
				EatBananaWarsGlowingBanana();
				break;
			case BananaWarsQuestion.Bandage:
				_bananaWarsCash -= 1000L;
				_bananaWarsDamage = 0;
				break;
			}
		}
	}

	private void EatBananaWarsGlowingBanana()
	{
		int num = UnityEngine.Random.Range(0, 100);
		if (num < 15)
		{
			EndBananaWarsGame("THE BANANA WAS ROTTEN! YOU FEEL TERRIBLE AND HEAD HOME FOR GOOD.");
		}
		else if (num >= 30 && num < 42)
		{
			_bananaWarsSpace += 50;
			ShowBananaWarsMessage("YOU FEEL SUPER STRONG! YOUR BACKPACK NOW HOLDS " + 50 + " MORE BANANAS.");
			PlayBananaWarsSound(BananaWarsEventClip);
		}
		else if (num >= 42 && num < 54)
		{
			for (int i = 0; i < 3; i++)
			{
				_bananaWarsDay++;
				_bananaWarsDebt = (long)((double)_bananaWarsDebt * 1.1);
				_bananaWarsBank = (long)((double)_bananaWarsBank * 1.06);
			}
			if (_bananaWarsDay > 30)
			{
				EndBananaWarsGame("YOU PASSED OUT AND SLEPT THROUGH THE END OF YOUR " + 30 + " DAYS!");
				return;
			}
			ShowBananaWarsMessage("YOU PASS OUT AND WAKE UP " + 3 + " DAYS LATER. THE LOAN MONKE'S INTEREST DIDN'T SLEEP.");
			PlayBananaWarsSound(BananaWarsHitClip);
		}
		else if (num >= 54 && num < 64 && _bananaWarsDay > 1)
		{
			int num2 = Mathf.Min(3, _bananaWarsDay - 1);
			_bananaWarsDay -= num2;
			ShowBananaWarsMessage("TIME RUNS BACKWARDS! YOU GET " + num2 + ((num2 == 1) ? " DAY" : " DAYS") + " BACK.");
			PlayBananaWarsSound(BananaWarsEventClip);
		}
		else if (num >= 64 && num < 74 && _bananaWarsDebt > 0)
		{
			_bananaWarsDebt = 0L;
			ShowBananaWarsMessage("YOU FORGET EVERYTHING... AND SO DOES THE LOAN MONKE! YOUR DEBT IS GONE.");
			PlayBananaWarsSound(BananaWarsSellClip);
		}
		else if (num >= 74 && num < 84)
		{
			_bananaWarsDamage = 0;
			_bananaWarsSlingshots++;
			ShowBananaWarsMessage("YOU FEEL INVINCIBLE! YOU'RE ALL HEALED, AND THERE'S A FREE SLINGSHOT STUCK IN YOUR FUR.");
			PlayBananaWarsSound(BananaWarsEventClip);
		}
		else if (num >= 84 && num < 92)
		{
			for (int j = 0; j < _bananaWarsPrices.Length; j++)
			{
				_bananaWarsPrices[j] = Math.Max(1L, (long)((float)_bananaWarsPrices[j] * UnityEngine.Random.Range(0.25f, 4f)));
			}
			ShowBananaWarsMessage("YOUR GLOWING BURP SPOOKS THE MARKET! EVERY PRICE HERE GOES WILD.");
			PlayBananaWarsSound(BananaWarsEventClip);
		}
		else if (num >= 92 && num < 97 && BananaWarsBananasHeld > 0)
		{
			int bananaWarsBananasHeld = BananaWarsBananasHeld;
			for (int k = 0; k < _bananaWarsHeld.Length; k++)
			{
				_bananaWarsHeld[k] = 0;
			}
			_bananaWarsHeld[0] = bananaWarsBananasHeld;
			ShowBananaWarsMessage("EVERYTHING YOU TOUCH TURNS TO GOLD! " + ((bananaWarsBananasHeld == 1) ? "YOUR BANANA IS " : ("ALL " + bananaWarsBananasHeld + " OF YOUR BANANAS ARE ")) + BananaWarsBananas[0] + " NOW.");
			PlayBananaWarsSound(BananaWarsSellClip);
		}
		else if (num >= 97)
		{
			StartBananaWarsChase(BananaWarsChaseSizes[BananaWarsChaseSizes.Length - 1]);
			_bananaWarsChaseIntro = "OFFICER PEEL SMELLS THE BANANA ON YOUR BREATH! " + _bananaWarsChaseIntro;
			PlayBananaWarsSound(BananaWarsChaseClip);
		}
		else
		{
			long num3 = (long)UnityEngine.Random.Range(10, 51) * 1000L;
			_bananaWarsCash += num3;
			ShowBananaWarsMessage("YOU COUGH UP A PILE OF COINS! YOU GAINED " + FormatBananaWarsMoney(num3) + ".");
			PlayBananaWarsSound(BananaWarsSellClip);
		}
	}

	private static int GetBananaWarsScore(long netWorth)
	{
		if (netWorth <= 0)
		{
			return 0;
		}
		double num = Math.Log10((double)netWorth / 10000.0) / Math.Log10(1000.0);
		return (int)Math.Round(Math.Clamp(100.0 * num, 1.0, 100.0));
	}

	private void EndBananaWarsGame(string reason)
	{
		_bananaWarsInGame = false;
		DeleteBananaWarsSave();
		_bananaWarsEndReason = reason;
		_bananaWarsNetWorth = _bananaWarsCash + _bananaWarsBank - _bananaWarsDebt;
		_bananaWarsScore = GetBananaWarsScore(_bananaWarsNetWorth);
		_bananaWarsNewBest = _bananaWarsScore > _bananaWarsBestScore;
		if (_bananaWarsNewBest)
		{
			_bananaWarsBestScore = _bananaWarsScore;
			PlayerPrefs.SetInt("bananaWarsBestScore", _bananaWarsBestScore);
			PlayerPrefs.Save();
		}
		SaveBananaWarsRun(new BananaWarsRun
		{
			Score = _bananaWarsScore,
			Days = Mathf.Clamp(_bananaWarsDay, 1, 30),
			Money = _bananaWarsNetWorth
		});
		_bananaWarsPage = BananaWarsPage.GameOver;
		PlayBananaWarsSound((_bananaWarsNewBest && _bananaWarsScore > 0) ? BananaWarsNewBestClip : BananaWarsGameOverClip);
	}

	private void LoadBananaWarsRuns()
	{
		if (_bananaWarsRuns != null)
		{
			return;
		}
		_bananaWarsRuns = new List<BananaWarsRun>();
		string[] array = PlayerPrefs.GetString("bananaWarsRuns", string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split(',');
			if (array2.Length == 3 && int.TryParse(array2[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && int.TryParse(array2[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2) && long.TryParse(array2[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var result3))
			{
				_bananaWarsRuns.Add(new BananaWarsRun
				{
					Score = result,
					Days = result2,
					Money = result3
				});
			}
		}
		_bananaWarsRuns.Sort(CompareBananaWarsRuns);
	}

	private static int CompareBananaWarsRuns(BananaWarsRun a, BananaWarsRun b)
	{
		if (a.Score != b.Score)
		{
			return b.Score.CompareTo(a.Score);
		}
		if (a.Money != b.Money)
		{
			return b.Money.CompareTo(a.Money);
		}
		return a.Days.CompareTo(b.Days);
	}

	private void SaveBananaWarsRun(BananaWarsRun run)
	{
		LoadBananaWarsRuns();
		int i;
		for (i = 0; i < _bananaWarsRuns.Count && CompareBananaWarsRuns(_bananaWarsRuns[i], run) <= 0; i++)
		{
		}
		_bananaWarsRuns.Insert(i, run);
		if (_bananaWarsRuns.Count > 10)
		{
			_bananaWarsRuns.RemoveRange(10, _bananaWarsRuns.Count - 10);
		}
		_bananaWarsLastRunRank = ((i < 10) ? i : (-1));
		StringBuilder stringBuilder = new StringBuilder();
		foreach (BananaWarsRun bananaWarsRun in _bananaWarsRuns)
		{
			if (stringBuilder.Length > 0)
			{
				stringBuilder.Append(';');
			}
			stringBuilder.Append(bananaWarsRun.Score.ToString(CultureInfo.InvariantCulture)).Append(',').Append(bananaWarsRun.Days.ToString(CultureInfo.InvariantCulture))
				.Append(',')
				.Append(bananaWarsRun.Money.ToString(CultureInfo.InvariantCulture));
		}
		PlayerPrefs.SetString("bananaWarsRuns", stringBuilder.ToString());
		PlayerPrefs.Save();
	}

	private void OpenBananaWarsHelp()
	{
		_bananaWarsHelpReturn = _bananaWarsPage;
		_bananaWarsHelpPage = 0;
		_bananaWarsPage = BananaWarsPage.Help;
	}

	private void StartBananaWarsAmount(BananaWarsAmountAction action, int banana = 0)
	{
		_bananaWarsAmountAction = action;
		_bananaWarsAmountBanana = banana;
		_bananaWarsAmountText = string.Empty;
		_bananaWarsPage = BananaWarsPage.Amount;
	}

	private long GetBananaWarsAmountMost()
	{
		switch (_bananaWarsAmountAction)
		{
		case BananaWarsAmountAction.Buy:
		{
			long num = _bananaWarsPrices[_bananaWarsAmountBanana];
			return Math.Max(0L, Math.Min((num > 0) ? (_bananaWarsCash / num) : 0, BananaWarsFreeSpace));
		}
		case BananaWarsAmountAction.Sell:
			return _bananaWarsHeld[_bananaWarsAmountBanana];
		case BananaWarsAmountAction.Borrow:
			return 5000L;
		case BananaWarsAmountAction.Repay:
			return Math.Min(_bananaWarsCash, _bananaWarsDebt);
		case BananaWarsAmountAction.Deposit:
			return _bananaWarsCash;
		case BananaWarsAmountAction.Withdraw:
			return _bananaWarsBank;
		default:
			return 0L;
		}
	}

	private void ConfirmBananaWarsAmount()
	{
		long result = 0L;
		if (_bananaWarsAmountText.Length > 0)
		{
			long.TryParse(_bananaWarsAmountText, NumberStyles.None, CultureInfo.InvariantCulture, out result);
		}
		_bananaWarsPage = BananaWarsPage.Market;
		if (result <= 0)
		{
			return;
		}
		if (result > GetBananaWarsAmountMost())
		{
			_bananaWarsStatus = GetBananaWarsTooMuchText(result);
			_bananaWarsAmountText = string.Empty;
			_bananaWarsPage = BananaWarsPage.Amount;
			return;
		}
		int bananaWarsAmountBanana = _bananaWarsAmountBanana;
		BananaWarsAmountAction bananaWarsAmountAction = _bananaWarsAmountAction;
		bool flag = bananaWarsAmountAction == BananaWarsAmountAction.Buy || bananaWarsAmountAction == BananaWarsAmountAction.Repay || bananaWarsAmountAction == BananaWarsAmountAction.Deposit;
		PlayBananaWarsSound(flag ? BananaWarsBuyClip : BananaWarsSellClip);
		switch (bananaWarsAmountAction)
		{
		case BananaWarsAmountAction.Buy:
			_bananaWarsCash -= result * _bananaWarsPrices[bananaWarsAmountBanana];
			_bananaWarsHeld[bananaWarsAmountBanana] += (int)result;
			break;
		case BananaWarsAmountAction.Sell:
			_bananaWarsCash += result * _bananaWarsPrices[bananaWarsAmountBanana];
			_bananaWarsHeld[bananaWarsAmountBanana] -= (int)result;
			break;
		case BananaWarsAmountAction.Borrow:
			_bananaWarsCash += result;
			_bananaWarsDebt += result;
			break;
		case BananaWarsAmountAction.Repay:
			_bananaWarsCash -= result;
			_bananaWarsDebt -= result;
			break;
		case BananaWarsAmountAction.Deposit:
			_bananaWarsCash -= result;
			_bananaWarsBank += result;
			break;
		case BananaWarsAmountAction.Withdraw:
			_bananaWarsCash += result;
			_bananaWarsBank -= result;
			break;
		}
	}

	private string GetBananaWarsTooMuchText(long amount)
	{
		switch (_bananaWarsAmountAction)
		{
		case BananaWarsAmountAction.Buy:
			if (amount <= BananaWarsFreeSpace)
			{
				return "YOU CAN'T AFFORD THAT MANY!";
			}
			return "YOUR BACKPACK CAN'T HOLD THAT MANY!";
		case BananaWarsAmountAction.Sell:
			return "YOU DON'T HAVE THAT MANY!";
		case BananaWarsAmountAction.Borrow:
			return "THE LOAN MONKE THINKS YOU'RE CRAZY!";
		case BananaWarsAmountAction.Repay:
			if (amount <= _bananaWarsDebt)
			{
				return "YOU DON'T HAVE THAT MUCH!";
			}
			return "YOU DON'T OWE THAT MUCH!";
		default:
			return "YOU DON'T HAVE THAT MUCH!";
		}
	}

	private void ProcessBananaWarsState(GorillaKeyboardBindings buttonPressed)
	{
		bool flag = buttonPressed.FromNumberBindingToInt(out var result);
		int num = ((flag && result >= 1 && result <= BananaWarsBananas.Length) ? (result - 1) : (-1));
		BananaWarsPage bananaWarsPage = _bananaWarsPage;
		if (bananaWarsPage != BananaWarsPage.Amount)
		{
			_bananaWarsStatus = string.Empty;
		}
		string text = ((bananaWarsPage == BananaWarsPage.Amount && buttonPressed == GorillaKeyboardBindings.enter) ? string.Empty : _bananaWarsStatus);
		switch (bananaWarsPage)
		{
		case BananaWarsPage.Title:
			if (buttonPressed == GorillaKeyboardBindings.enter)
			{
				_bananaWarsPage = ((!_bananaWarsInGame) ? BananaWarsPage.Intro : _bananaWarsResumePage);
				break;
			}
			if (buttonPressed == GorillaKeyboardBindings.N && _bananaWarsInGame)
			{
				_bananaWarsPage = BananaWarsPage.ConfirmNewGame;
				break;
			}
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.H:
				_bananaWarsPage = BananaWarsPage.HighScores;
				break;
			case GorillaKeyboardBindings.Q:
				OpenBananaWarsHelp();
				break;
			case GorillaKeyboardBindings.delete:
				ExitBananaWars();
				break;
			}
			break;
		case BananaWarsPage.Help:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.enter:
				if (_bananaWarsHelpPage < BananaWarsHelpPages.Length - 1)
				{
					_bananaWarsHelpPage++;
				}
				else
				{
					_bananaWarsPage = _bananaWarsHelpReturn;
				}
				break;
			case GorillaKeyboardBindings.down:
				_bananaWarsHelpPage = (_bananaWarsHelpPage + 1) % BananaWarsHelpPages.Length;
				break;
			case GorillaKeyboardBindings.up:
				_bananaWarsHelpPage = (_bananaWarsHelpPage + BananaWarsHelpPages.Length - 1) % BananaWarsHelpPages.Length;
				break;
			case GorillaKeyboardBindings.delete:
			case GorillaKeyboardBindings.Q:
				_bananaWarsPage = _bananaWarsHelpReturn;
				break;
			}
			break;
		case BananaWarsPage.ConfirmNewGame:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.Y:
				StartBananaWarsGame();
				break;
			case GorillaKeyboardBindings.delete:
			case GorillaKeyboardBindings.N:
				_bananaWarsPage = BananaWarsPage.Title;
				break;
			}
			break;
		case BananaWarsPage.HighScores:
			if (buttonPressed == GorillaKeyboardBindings.delete || buttonPressed == GorillaKeyboardBindings.enter)
			{
				_bananaWarsPage = BananaWarsPage.Title;
			}
			break;
		case BananaWarsPage.Intro:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.enter:
				StartBananaWarsGame();
				break;
			case GorillaKeyboardBindings.delete:
				ExitBananaWars();
				break;
			}
			break;
		case BananaWarsPage.Market:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.Q:
				OpenBananaWarsHelp();
				break;
			case GorillaKeyboardBindings.B:
				_bananaWarsPage = BananaWarsPage.PickBuy;
				break;
			case GorillaKeyboardBindings.S:
				_bananaWarsPage = BananaWarsPage.PickSell;
				break;
			case GorillaKeyboardBindings.J:
				_bananaWarsPage = BananaWarsPage.Jet;
				break;
			case GorillaKeyboardBindings.L:
				if (_bananaWarsLocation == 0)
				{
					_bananaWarsPage = BananaWarsPage.LoanMonke;
				}
				else
				{
					_bananaWarsStatus = "THE LOAN MONKE IS IN THE " + BananaWarsLocations[0] + ".";
				}
				break;
			case GorillaKeyboardBindings.K:
				if (_bananaWarsLocation == 0)
				{
					_bananaWarsPage = BananaWarsPage.Bank;
				}
				else
				{
					_bananaWarsStatus = "THE BANK IS IN THE " + BananaWarsLocations[0] + ".";
				}
				break;
			case GorillaKeyboardBindings.delete:
				ExitBananaWars();
				break;
			}
			break;
		case BananaWarsPage.PickBuy:
		case BananaWarsPage.PickSell:
			if (num >= 0)
			{
				if (bananaWarsPage == BananaWarsPage.PickSell && _bananaWarsHeld[num] == 0)
				{
					_bananaWarsStatus = "YOU HAVE NO " + BananaWarsBananas[num] + " BANANAS!";
					_bananaWarsPage = BananaWarsPage.Market;
				}
				else
				{
					StartBananaWarsAmount((bananaWarsPage != BananaWarsPage.PickBuy) ? BananaWarsAmountAction.Sell : BananaWarsAmountAction.Buy, num);
				}
			}
			else if (buttonPressed == GorillaKeyboardBindings.delete)
			{
				_bananaWarsPage = BananaWarsPage.Market;
			}
			break;
		case BananaWarsPage.Jet:
			if (num >= 0 && num < BananaWarsLocations.Length)
			{
				JetBananaWars(num);
			}
			else if (buttonPressed == GorillaKeyboardBindings.delete)
			{
				_bananaWarsPage = BananaWarsPage.Market;
			}
			break;
		case BananaWarsPage.LoanMonke:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.R:
				StartBananaWarsAmount(BananaWarsAmountAction.Repay);
				break;
			case GorillaKeyboardBindings.B:
				StartBananaWarsAmount(BananaWarsAmountAction.Borrow);
				break;
			case GorillaKeyboardBindings.delete:
				_bananaWarsPage = BananaWarsPage.Market;
				break;
			}
			break;
		case BananaWarsPage.Bank:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.D:
				StartBananaWarsAmount(BananaWarsAmountAction.Deposit);
				break;
			case GorillaKeyboardBindings.W:
				StartBananaWarsAmount(BananaWarsAmountAction.Withdraw);
				break;
			case GorillaKeyboardBindings.delete:
				_bananaWarsPage = BananaWarsPage.Market;
				break;
			}
			break;
		case BananaWarsPage.Amount:
			if (flag)
			{
				_bananaWarsStatus = string.Empty;
				if (_bananaWarsAmountText.Length < 9 && (result > 0 || _bananaWarsAmountText.Length > 0))
				{
					_bananaWarsAmountText += result;
				}
				break;
			}
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.M:
			{
				_bananaWarsStatus = string.Empty;
				long bananaWarsAmountMost = GetBananaWarsAmountMost();
				_bananaWarsAmountText = ((bananaWarsAmountMost > 0) ? bananaWarsAmountMost.ToString(CultureInfo.InvariantCulture) : string.Empty);
				break;
			}
			case GorillaKeyboardBindings.enter:
				_bananaWarsStatus = string.Empty;
				ConfirmBananaWarsAmount();
				break;
			case GorillaKeyboardBindings.delete:
				_bananaWarsStatus = string.Empty;
				if (_bananaWarsAmountText.Length > 0)
				{
					_bananaWarsAmountText = _bananaWarsAmountText.Substring(0, _bananaWarsAmountText.Length - 1);
				}
				else
				{
					_bananaWarsPage = BananaWarsPage.Market;
				}
				break;
			}
			break;
		case BananaWarsPage.Message:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.enter:
				_bananaWarsPage = _bananaWarsAfterMessage;
				break;
			case GorillaKeyboardBindings.delete:
				ExitBananaWars();
				break;
			}
			break;
		case BananaWarsPage.Question:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.Y:
				AnswerBananaWarsQuestion(yes: true);
				break;
			case GorillaKeyboardBindings.N:
				AnswerBananaWarsQuestion(yes: false);
				break;
			case GorillaKeyboardBindings.delete:
				ExitBananaWars();
				break;
			}
			break;
		case BananaWarsPage.Chase:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.R:
				RunFromBananaWarsChase();
				break;
			case GorillaKeyboardBindings.F:
				FightBananaWarsChase();
				break;
			case GorillaKeyboardBindings.delete:
				ExitBananaWars();
				break;
			}
			break;
		case BananaWarsPage.GameOver:
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.enter:
				StartBananaWarsGame();
				break;
			case GorillaKeyboardBindings.delete:
				_bananaWarsPage = BananaWarsPage.Title;
				ExitBananaWars();
				break;
			}
			break;
		}
		if (_bananaWarsStatus.Length > 0 && _bananaWarsStatus != text)
		{
			PlayBananaWarsSound(BananaWarsErrorClip);
		}
	}

	private static string FormatBananaWarsMoney(long amount)
	{
		return ((amount < 0) ? "-$" : "$") + Math.Abs(amount).ToString("N0", CultureInfo.InvariantCulture);
	}

	private static string FormatBananaWarsMoneyShort(long amount)
	{
		long num = Math.Abs(amount);
		if (num < 10000)
		{
			return FormatBananaWarsMoney(amount);
		}
		string text = ((amount < 0) ? "-$" : "$");
		if (num < 1000000)
		{
			return text + (num / 1000).ToString(CultureInfo.InvariantCulture) + "K";
		}
		if (num < 10000000)
		{
			return text + ((double)(num / 100000) / 10.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";
		}
		if (num < 1000000000)
		{
			return text + (num / 1000000).ToString(CultureInfo.InvariantCulture) + "M";
		}
		return text + Math.Min(num / 1000000000, 999L).ToString(CultureInfo.InvariantCulture) + "B";
	}

	private void BananaWarsScreen()
	{
		if (_bananaWarsBestScore < 0)
		{
			_bananaWarsBestScore = PlayerPrefs.GetInt("bananaWarsBestScore", 0);
		}
		LoadBananaWarsGame();
		if (!_bananaWarsInGame && _bananaWarsPage != BananaWarsPage.Intro && _bananaWarsPage != BananaWarsPage.GameOver && _bananaWarsPage != BananaWarsPage.HighScores && _bananaWarsPage != BananaWarsPage.Help)
		{
			_bananaWarsPage = BananaWarsPage.Title;
		}
		for (int i = 0; i < 13; i++)
		{
			_bananaWarsRows[i] = string.Empty;
		}
		_bananaWarsHighlights.Clear();
		string text = (_bananaWarsInGame ? (" DAY " + Mathf.Min(_bananaWarsDay, 30) + "/" + 30 + " ") : " V1.0 ");
		string text2 = (_bananaWarsInGame ? (" " + BananaWarsLocations[_bananaWarsLocation] + " ") : string.Empty);
		string text3 = " DELETE: LEAVE ";
		switch (_bananaWarsPage)
		{
		case BananaWarsPage.Title:
			DrawBananaWarsTitle();
			text = " V1.0 ";
			text2 = string.Empty;
			break;
		case BananaWarsPage.ConfirmNewGame:
			DrawBananaWarsMessage("START A NEW GAME? YOUR GAME ON DAY " + Mathf.Min(_bananaWarsDay, 30) + " WILL BE LOST!");
			SetBananaWarsHintRow("Y: YES", "N: NO");
			text = " V1.0 ";
			text2 = string.Empty;
			text3 = " DELETE: BACK ";
			break;
		case BananaWarsPage.Market:
			DrawBananaWarsMarket();
			SetBananaWarsStatusRow(_bananaWarsStatus);
			text3 = " Q: HELP  DELETE: LEAVE ";
			SetBananaWarsHintRow((_bananaWarsLocation != 0) ? BananaWarsMarketHint : new string[5]
			{
				BananaWarsMarketHint[0],
				BananaWarsMarketHint[1],
				BananaWarsMarketHint[2],
				BananaWarsHomeHint[0],
				BananaWarsHomeHint[1]
			});
			break;
		case BananaWarsPage.PickBuy:
		case BananaWarsPage.PickSell:
			DrawBananaWarsMarket();
			SetBananaWarsStatusRow((_bananaWarsPage == BananaWarsPage.PickBuy) ? "BUY WHICH BANANA?" : "SELL WHICH BANANA?");
			SetBananaWarsHintRow("1-6: PICK A BANANA");
			text3 = " DELETE: BACK ";
			break;
		case BananaWarsPage.Amount:
		{
			DrawBananaWarsMarket();
			SetBananaWarsStatusRow((_bananaWarsStatus.Length > 0) ? _bananaWarsStatus : (GetBananaWarsAmountPrompt() + _bananaWarsAmountText + "_"));
			long bananaWarsAmountMost = GetBananaWarsAmountMost();
			bool flag = _bananaWarsAmountAction != BananaWarsAmountAction.Buy && _bananaWarsAmountAction != BananaWarsAmountAction.Sell;
			SetBananaWarsHintRow("M: MAX (" + (flag ? FormatBananaWarsMoney(bananaWarsAmountMost) : bananaWarsAmountMost.ToString("N0", CultureInfo.InvariantCulture)) + ")", "ENTER: OK");
			text3 = " DELETE: BACK ";
			break;
		}
		case BananaWarsPage.Jet:
			DrawBananaWarsJet();
			SetBananaWarsStatusRow("JET WHERE?");
			SetBananaWarsHintRow("1-6: GO");
			text3 = " DELETE: STAY ";
			break;
		case BananaWarsPage.LoanMonke:
			DrawBananaWarsMarket();
			SetBananaWarsStatusRow("LOAN MONKE: YOU OWE " + FormatBananaWarsMoney(_bananaWarsDebt));
			SetBananaWarsHintRow("R: REPAY", "B: BORROW");
			text3 = " DELETE: BACK ";
			break;
		case BananaWarsPage.Bank:
			DrawBananaWarsMarket();
			SetBananaWarsStatusRow("BANK: YOU HAVE " + FormatBananaWarsMoney(_bananaWarsBank));
			SetBananaWarsHintRow("D: DEPOSIT", "W: WITHDRAW");
			text3 = " DELETE: BACK ";
			break;
		case BananaWarsPage.Intro:
			DrawBananaWarsMessage("YOU OWE THE LOAN MONKE " + FormatBananaWarsMoney(5000L) + ". YOU HAVE " + 30 + " DAYS TO TRADE BANANAS AROUND THE MAPS AND GET AS RICH AS YOU CAN!");
			SetBananaWarsHintRow("ENTER: START");
			break;
		case BananaWarsPage.Message:
			DrawBananaWarsMessage(_bananaWarsMessage);
			SetBananaWarsHintRow("ENTER: OK");
			break;
		case BananaWarsPage.Question:
			DrawBananaWarsMessage(_bananaWarsMessage);
			SetBananaWarsHintRow("Y: YES", "N: NO");
			break;
		case BananaWarsPage.Chase:
			DrawBananaWarsChase();
			SetBananaWarsHintRow("R: RUN", "F: FIGHT");
			break;
		case BananaWarsPage.HighScores:
			DrawBananaWarsHighScores();
			text3 = " DELETE: BACK ";
			break;
		case BananaWarsPage.Help:
			DrawBananaWarsHelp();
			text = " HELP " + (_bananaWarsHelpPage + 1) + "/" + BananaWarsHelpPages.Length + " ";
			SetBananaWarsHintRow("UP/DOWN: PAGE", (_bananaWarsHelpPage < BananaWarsHelpPages.Length - 1) ? "ENTER: NEXT" : "ENTER: DONE");
			text3 = " DELETE: BACK ";
			break;
		case BananaWarsPage.GameOver:
			DrawBananaWarsGameOver();
			SetBananaWarsHintRow("ENTER: PLAY AGAIN");
			text2 = string.Empty;
			text = " V1.0 ";
			break;
		}
		_bananaWarsScreen.Clear();
		_bananaWarsScreen.Append('#');
		AppendColored(_bananaWarsScreen, " BANANA WARS ", OptionTextHighlightColor);
		_bananaWarsScreen.Append('#', Mathf.Max(1, 42 - " BANANA WARS ".Length - text.Length));
		_bananaWarsScreen.Append(text);
		_bananaWarsScreen.Append('#');
		for (int j = 0; j < 13; j++)
		{
			_bananaWarsScreen.Append('\n');
			_bananaWarsScreen.Append('#');
			AppendBananaWarsRow(j);
			_bananaWarsScreen.Append('#');
		}
		_bananaWarsScreen.Append('\n');
		_bananaWarsScreen.Append('#');
		if (text2.Length > 0)
		{
			AppendColored(_bananaWarsScreen, text2, OptionTextHighlightColor);
		}
		_bananaWarsScreen.Append('#', Mathf.Max(1, 42 - text2.Length - text3.Length));
		_bananaWarsScreen.Append(text3);
		_bananaWarsScreen.Append('#');
		screenText.Set(_bananaWarsScreen.ToString());
	}

	private void AppendBananaWarsRow(int row)
	{
		string text = _bananaWarsRows[row];
		if (text.Length > 42)
		{
			text = text.Substring(0, 42);
		}
		text = text.PadRight(42);
		int num = 0;
		foreach (var (num2, num3, a) in _bananaWarsHighlights)
		{
			if (num2 == row && num3 >= num && num3 < 42)
			{
				int num4 = Mathf.Min(a, 42 - num3);
				_bananaWarsScreen.Append(text, num, num3 - num);
				AppendColored(_bananaWarsScreen, text.Substring(num3, num4), OptionTextHighlightColor);
				num = num3 + num4;
			}
		}
		_bananaWarsScreen.Append(text, num, 42 - num);
	}

	private void SetBananaWarsRow(int row, string text, bool highlight = false)
	{
		if (row >= 0 && row < 13)
		{
			_bananaWarsRows[row] = text;
			if (highlight && text.Length > 0)
			{
				_bananaWarsHighlights.Add((row, 0, text.Length));
			}
		}
	}

	private void SetBananaWarsRowCentered(int row, string text, bool highlight = false)
	{
		if (row >= 0 && row < 13)
		{
			int num = Mathf.Max(0, (42 - text.Length) / 2);
			_bananaWarsRows[row] = new string(' ', num) + text;
			if (highlight && text.Length > 0)
			{
				_bananaWarsHighlights.Add((row, num, text.Length));
			}
		}
	}

	private int SetBananaWarsWrappedCentered(int row, string text, bool highlight = false)
	{
		WrapBananaWarsText(text, 40);
		foreach (string item in _bananaWarsWrapped)
		{
			SetBananaWarsRowCentered(row++, item, highlight);
		}
		return row;
	}

	private void WrapBananaWarsText(string text, int width)
	{
		_bananaWarsWrapped.Clear();
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = text.Split(' ');
		foreach (string text2 in array)
		{
			if (text2.Length != 0)
			{
				if (stringBuilder.Length > 0 && stringBuilder.Length + 1 + text2.Length > width)
				{
					_bananaWarsWrapped.Add(stringBuilder.ToString());
					stringBuilder.Clear();
				}
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(text2);
			}
		}
		if (stringBuilder.Length > 0)
		{
			_bananaWarsWrapped.Add(stringBuilder.ToString());
		}
	}

	private void SetBananaWarsStatusRow(string text)
	{
		int num = 11;
		_bananaWarsRows[num] = " " + text;
		if (text.Length > 0)
		{
			_bananaWarsHighlights.Add((num, 1, text.Length));
		}
	}

	private void SetBananaWarsHintRow(params string[] hints)
	{
		int num = 12;
		int num2 = 1;
		string[] array = hints;
		foreach (string text in array)
		{
			num2 += text.Length;
		}
		string text2 = ((num2 + 2 * (hints.Length - 1) < 42) ? "  " : " ");
		StringBuilder stringBuilder = new StringBuilder();
		array = hints;
		foreach (string text3 in array)
		{
			stringBuilder.Append((stringBuilder.Length == 0) ? " " : text2);
			int num3 = text3.IndexOf(':');
			if (num3 > 0)
			{
				_bananaWarsHighlights.Add((num, stringBuilder.Length, num3));
			}
			stringBuilder.Append(text3);
		}
		_bananaWarsRows[num] = stringBuilder.ToString();
	}

	private void DrawBananaWarsTitle()
	{
		int length = BananaWarsTitleBanana[0].Length;
		int num = 0;
		string[] bananaWarsTitleArt = BananaWarsTitleArt;
		foreach (string text in bananaWarsTitleArt)
		{
			num = Mathf.Max(num, text.Length);
		}
		int num2 = Mathf.Max(0, (42 - length - 1 - num) / 2);
		int num3 = num2 + length + 1;
		int num4 = num2 + (length - BananaWarsTitleWars[0].Length) / 2;
		int num5 = Mathf.Max(BananaWarsTitleBanana.Length + BananaWarsTitleWars.Length, BananaWarsTitleArt.Length);
		for (int j = 0; j < num5 && j < 13; j++)
		{
			string text2 = string.Empty;
			if (j < BananaWarsTitleBanana.Length)
			{
				text2 = new string(' ', num2) + BananaWarsTitleBanana[j];
				_bananaWarsHighlights.Add((j, num2, BananaWarsTitleBanana[j].Length));
			}
			else if (j - BananaWarsTitleBanana.Length < BananaWarsTitleWars.Length)
			{
				string text3 = BananaWarsTitleWars[j - BananaWarsTitleBanana.Length];
				text2 = new string(' ', num4) + text3;
				_bananaWarsHighlights.Add((j, num4, text3.Length));
			}
			if (j < BananaWarsTitleArt.Length)
			{
				text2 = text2.PadRight(num3) + BananaWarsTitleArt[j];
				_bananaWarsHighlights.Add((j, num3, BananaWarsTitleArt[j].Length));
			}
			_bananaWarsRows[j] = text2;
		}
		SetBananaWarsRowCentered(num5, "V1.0");
		SetBananaWarsRowCentered(num5 + 1, "BEST SCORE: " + Mathf.Max(0, _bananaWarsBestScore) + "/100" + ((_bananaWarsBestScore > 0) ? (" (" + GetBananaWarsScoreTitle(_bananaWarsBestScore) + ")") : string.Empty));
		if (_bananaWarsInGame)
		{
			SetBananaWarsRowCentered(num5 + 2, "SAVED GAME: DAY " + Mathf.Min(_bananaWarsDay, 30) + "/" + 30 + ", CASH " + FormatBananaWarsMoney(_bananaWarsCash));
			SetBananaWarsRowCentered(11, "ENTER: CONTINUE   N: NEW GAME");
			int num6 = (42 - "ENTER: CONTINUE".Length - "   ".Length - "N: NEW GAME".Length) / 2;
			_bananaWarsHighlights.Add((11, num6, 5));
			_bananaWarsHighlights.Add((11, num6 + "ENTER: CONTINUE".Length + "   ".Length, 1));
		}
		else
		{
			SetBananaWarsRowCentered(11, "PRESS ENTER TO START");
			_bananaWarsHighlights.Add((11, 17, 5));
		}
		SetBananaWarsRowCentered(12, "H: HIGH SCORES   Q: HELP & TIPS");
		int num7 = (42 - "H: HIGH SCORES".Length - "   ".Length - "Q: HELP & TIPS".Length) / 2;
		_bananaWarsHighlights.Add((12, num7, 1));
		_bananaWarsHighlights.Add((12, num7 + "H: HIGH SCORES".Length + "   ".Length, 1));
	}

	private void DrawBananaWarsHelp()
	{
		BananaWarsHelpPage bananaWarsHelpPage = BananaWarsHelpPages[_bananaWarsHelpPage];
		SetBananaWarsRow(0, " " + bananaWarsHelpPage.Title);
		_bananaWarsHighlights.Add((0, 1, bananaWarsHelpPage.Title.Length));
		int num = 2;
		if (bananaWarsHelpPage.IsTable)
		{
			for (int i = 0; i < bananaWarsHelpPage.Points.Length; i++)
			{
				if (num >= 12)
				{
					break;
				}
				SetBananaWarsRow(num, "   " + bananaWarsHelpPage.Points[i]);
				if (i == 0)
				{
					_bananaWarsHighlights.Add((num, 3, bananaWarsHelpPage.Points[i].Length));
				}
				num++;
			}
			return;
		}
		string[] points = bananaWarsHelpPage.Points;
		foreach (string text in points)
		{
			WrapBananaWarsText(text, 38);
			for (int k = 0; k < _bananaWarsWrapped.Count; k++)
			{
				if (num >= 12)
				{
					break;
				}
				SetBananaWarsRow(num++, ((k == 0) ? " - " : "   ") + _bananaWarsWrapped[k]);
			}
		}
	}

	private void DrawBananaWarsHighScores()
	{
		LoadBananaWarsRuns();
		string text = string.Format(CultureInfo.InvariantCulture, " {0,3} {1,5} {2,4} {3,7}  {4}", "#", "SCORE", "DAYS", "MONEY", "TITLE");
		SetBananaWarsRow(0, text);
		_bananaWarsHighlights.Add((0, 1, text.Length - 1));
		if (_bananaWarsRuns.Count == 0)
		{
			SetBananaWarsRowCentered(6, "NO FINISHED RUNS YET!");
			return;
		}
		for (int i = 0; i < _bananaWarsRuns.Count && i + 2 < 13; i++)
		{
			BananaWarsRun bananaWarsRun = _bananaWarsRuns[i];
			int num = i + 2;
			string text2 = string.Format(CultureInfo.InvariantCulture, " {0,3} {1,5} {2,4} {3,7}  {4}", i + 1 + ".", bananaWarsRun.Score, bananaWarsRun.Days, FormatBananaWarsMoneyShort(bananaWarsRun.Money), GetBananaWarsScoreTitle(bananaWarsRun.Score));
			SetBananaWarsRow(num, text2);
			if (i == _bananaWarsLastRunRank)
			{
				_bananaWarsHighlights.Add((num, 1, text2.Length - 1));
			}
		}
	}

	private void DrawBananaWarsMarket()
	{
		SetBananaWarsRow(0, string.Format(CultureInfo.InvariantCulture, "    {0,-13}{1,11}{2,10}", "BANANA", "PRICE", "HELD"));
		for (int i = 0; i < BananaWarsBananas.Length; i++)
		{
			int num = i + 1;
			SetBananaWarsRow(num, string.Format(CultureInfo.InvariantCulture, " {0}) {1,-13}{2,11}{3,10}", i + 1, BananaWarsBananas[i], FormatBananaWarsMoney(_bananaWarsPrices[i]), _bananaWarsHeld[i].ToString("N0", CultureInfo.InvariantCulture)));
			_bananaWarsHighlights.Add((num, 1, 2));
		}
		SetBananaWarsRow(8, string.Format(CultureInfo.InvariantCulture, " {0,-20}{1}", "CASH " + FormatBananaWarsMoney(_bananaWarsCash), "BANK " + FormatBananaWarsMoney(_bananaWarsBank)));
		SetBananaWarsRow(9, string.Format(CultureInfo.InvariantCulture, " {0,-20}{1}", "DEBT " + FormatBananaWarsMoney(_bananaWarsDebt), "BACKPACK " + BananaWarsBananasHeld + "/" + _bananaWarsSpace));
		SetBananaWarsRow(10, string.Format(CultureInfo.InvariantCulture, " {0,-20}{1}", "SLINGSHOTS " + _bananaWarsSlingshots, "DAMAGE " + _bananaWarsDamage + "/" + 50));
	}

	private void DrawBananaWarsJet()
	{
		SetBananaWarsRow(0, string.Format(CultureInfo.InvariantCulture, "    {0,-12}{1}", "WHERE", "RUMORS"));
		for (int i = 0; i < BananaWarsLocations.Length; i++)
		{
			int num = i + 2;
			string arg = BananaWarsLocations[i] + ((i == 0) ? "*" : string.Empty);
			string text;
			if (i == _bananaWarsLocation)
			{
				text = "(YOU ARE HERE)";
			}
			else if (!_bananaWarsForecastReady)
			{
				text = string.Empty;
			}
			else
			{
				text = GetBananaWarsEventName(_bananaWarsRumor[i]);
				if (text.Length == 0)
				{
					text = "-";
				}
			}
			SetBananaWarsRow(num, string.Format(CultureInfo.InvariantCulture, " {0}) {1,-12}{2}", i + 1, arg, text));
			_bananaWarsHighlights.Add((num, 1, 2));
		}
		SetBananaWarsRow(BananaWarsLocations.Length + 3, " * LOAN MONKE AND BANK");
		SetBananaWarsRow(BananaWarsLocations.Length + 4, " RUMORS AREN'T ALWAYS RIGHT!");
	}

	private void DrawBananaWarsMessage(string message)
	{
		WrapBananaWarsText(message, 40);
		int row = Mathf.Max(0, (11 - _bananaWarsWrapped.Count) / 2);
		SetBananaWarsWrappedCentered(row, message);
	}

	private void DrawBananaWarsChase()
	{
		int num = SetBananaWarsWrappedCentered(1, _bananaWarsChaseIntro, highlight: true);
		num++;
		SetBananaWarsRowCentered(num++, string.Format(CultureInfo.InvariantCulture, "{0,-14}{1,6}", "OFFICERS", _bananaWarsOfficers));
		SetBananaWarsRowCentered(num++, string.Format(CultureInfo.InvariantCulture, "{0,-14}{1,6}", "SLINGSHOTS", _bananaWarsSlingshots));
		SetBananaWarsRowCentered(num++, string.Format(CultureInfo.InvariantCulture, "{0,-14}{1,6}", "DAMAGE", _bananaWarsDamage + "/" + 50));
		num++;
		SetBananaWarsWrappedCentered(num, _bananaWarsChaseResult);
	}

	private void DrawBananaWarsGameOver()
	{
		SetBananaWarsRowCentered(1, "GAME OVER", highlight: true);
		int num = SetBananaWarsWrappedCentered(3, _bananaWarsEndReason);
		num++;
		SetBananaWarsRowCentered(num++, "MONEY AFTER DEBT: " + FormatBananaWarsMoney(_bananaWarsNetWorth));
		SetBananaWarsRowCentered(num++, "SCORE: " + _bananaWarsScore + "/100");
		SetBananaWarsRowCentered(num++, "TITLE: " + GetBananaWarsScoreTitle(_bananaWarsScore), highlight: true);
		if (_bananaWarsNewBest && _bananaWarsScore > 0)
		{
			SetBananaWarsRowCentered(num, "NEW BEST SCORE!", highlight: true);
		}
		else
		{
			SetBananaWarsRowCentered(num, "BEST SCORE: " + _bananaWarsBestScore + "/100");
		}
	}

	private string GetBananaWarsAmountPrompt()
	{
		return _bananaWarsAmountAction switch
		{
			BananaWarsAmountAction.Buy => "BUY HOW MANY " + BananaWarsBananas[_bananaWarsAmountBanana] + "? ", 
			BananaWarsAmountAction.Sell => "SELL HOW MANY " + BananaWarsBananas[_bananaWarsAmountBanana] + "? ", 
			BananaWarsAmountAction.Borrow => "BORROW HOW MUCH? $", 
			BananaWarsAmountAction.Repay => "REPAY HOW MUCH? $", 
			BananaWarsAmountAction.Deposit => "DEPOSIT HOW MUCH? $", 
			_ => "WITHDRAW HOW MUCH? $", 
		};
	}

	private void InitializeColorState()
	{
		redValue = PlayerPrefs.GetFloat("redValue", 0f);
		greenValue = PlayerPrefs.GetFloat("greenValue", 0f);
		blueValue = PlayerPrefs.GetFloat("blueValue", 0f);
		colorCursorLine = 0;
		GorillaTagger.Instance.UpdateColor(redValue, greenValue, blueValue);
	}

	private void ProcessColorState(GorillaKeyboardBindings buttonPressed)
	{
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			colorCursorLine = 0;
			return;
		case GorillaKeyboardBindings.option2:
			colorCursorLine = 1;
			return;
		case GorillaKeyboardBindings.option3:
			colorCursorLine = 2;
			return;
		case GorillaKeyboardBindings.enter:
			return;
		}
		if (buttonPressed < GorillaKeyboardBindings.up)
		{
			switch (colorCursorLine)
			{
			case 0:
				redValue = (float)buttonPressed / 9f;
				PlayerPrefs.SetFloat("redValue", redValue);
				break;
			case 1:
				greenValue = (float)buttonPressed / 9f;
				PlayerPrefs.SetFloat("greenValue", greenValue);
				break;
			case 2:
				blueValue = (float)buttonPressed / 9f;
				PlayerPrefs.SetFloat("blueValue", blueValue);
				break;
			}
			GorillaTagger.Instance.UpdateColor(redValue, greenValue, blueValue);
			PlayerPrefs.Save();
			if (NetworkSystem.Instance.InRoom)
			{
				GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, redValue, greenValue, blueValue);
			}
		}
	}

	private void ColorScreen()
	{
		string localisedText = GetLocalisedText("COLOR_SELECT_INTRO", "USE THE OPTIONS BUTTONS TO SELECT THE COLOR TO UPDATE, THEN PRESS 0-9 TO SET A NEW VALUE.", "Color Screen");
		screenText.Set(localisedText);
		localisedText = GetLocalisedText("COLOR_RED", "RED", "Color Screen");
		screenText.Append("\n\n");
		screenText.Append(localisedText);
		screenText.Append(Mathf.FloorToInt(redValue * 9f) + ((colorCursorLine == 0) ? "<--" : ""));
		localisedText = GetLocalisedText("COLOR_GREEN", "GREEN", "Color Screen");
		screenText.Append("\n\n");
		screenText.Append(localisedText);
		screenText.Append(Mathf.FloorToInt(greenValue * 9f) + ((colorCursorLine == 1) ? "<--" : ""));
		localisedText = GetLocalisedText("COLOR_BLUE", "BLUE", "Color Screen");
		screenText.Append("\n\n");
		screenText.Append(localisedText);
		screenText.Append(Mathf.FloorToInt(blueValue * 9f) + ((colorCursorLine == 2) ? "<--" : ""));
	}

	public void UpdateColor(float red, float green, float blue)
	{
		redValue = Mathf.Clamp(red, 0f, 1f);
		greenValue = Mathf.Clamp(green, 0f, 1f);
		blueValue = Mathf.Clamp(blue, 0f, 1f);
	}

	private void InitializeCreditsState()
	{
	}

	private void ProcessCreditsState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed == GorillaKeyboardBindings.enter)
		{
			creditsView.ProcessButtonPress(buttonPressed);
		}
	}

	private void CreditsScreen()
	{
		screenText.Set(creditsView.GetScreenText());
	}

	private void AddCrossplayPage()
	{
		if (GorillaServer.CrossplayOptIn && !OrderList.Exists((StateOrderItem item) => item.State == ComputerState.Crossplay))
		{
			int num = OrderList.FindIndex((StateOrderItem item) => item.State == ComputerState.Queue);
			OrderList.Insert((num < 0) ? OrderList.Count : (num + 1), new StateOrderItem(ComputerState.Crossplay));
		}
	}

	private static bool LoadCrossplayEnabled()
	{
		return PlayerPrefs.GetInt("crossplayEnabled", CrossplayEnabledByDefault ? 1 : 0) == 1;
	}

	private void SetCrossplayEnabled(bool isEnabled)
	{
		crossplayEnabled = isEnabled;
		PlayerPrefs.SetInt("crossplayEnabled", isEnabled ? 1 : 0);
		PlayerPrefs.Save();
	}

	private void InitializeCrossplayState()
	{
		crossplayEnabled = LoadCrossplayEnabled();
	}

	private void ProcessCrossplayState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed == GorillaKeyboardBindings.option1 && !CrossplayAlwaysOn)
		{
			SetCrossplayEnabled(!CrossplayEnabled);
		}
	}

	private void CrossplayScreen()
	{
		string text = "CROSSPLAY LETS YOU PLAY WITH PLAYERS ON OTHER PLATFORMS WHEN IN PUBLIC ROOMS. CROSSPLAY IS ALWAYS ENABLED IN PRIVATE ROOMS.";
		screenText.Set(text + "\n\n");
		if (CrossplayAlwaysOn)
		{
			screenText.Append("CROSSPLAY IS ALWAYS ON FOR STEAM/PC BUILDS.\n\n");
		}
		else
		{
			text = "PRESS OPTION 1 TO TOGGLE CROSSPLAY.";
			TryColorOptionNumbers(text, out var colored, (1, CrossplayToggleColor));
			screenText.Append(colored + " ");
			screenText.Append("CHANGES APPLY THE NEXT TIME YOU JOIN A ROOM.\n\n");
		}
		screenText.Append("CROSSPLAY: ");
		string key = (CrossplayEnabled ? "ON_KEY" : "OFF_KEY");
		screenText.Append(GetLocalisedText(key, CrossplayEnabled ? "ON" : "OFF", "Crossplay Screen"));
	}

	public DateTime GetServerTime()
	{
		return startupTime + TimeSpan.FromSeconds(Time.realtimeSinceStartup);
	}

	public void AddServerTime(int m)
	{
		startupTime = startupTime.AddMinutes(m);
		if (ScheduledEventManager.Instance != null)
		{
			ScheduledEventManager.Instance.AddMinutes(m);
		}
	}

	private static bool IsValidVStumpModePrefix(char c)
	{
		if (c != 'A' && c != 'B')
		{
			return c == 'C';
		}
		return true;
	}

	public bool IsVStumpRoomName(string roomName)
	{
		if (string.IsNullOrEmpty(roomName) || string.IsNullOrEmpty(virtualStumpRoomPrepend))
		{
			return false;
		}
		if (roomName.Length > 1 && IsValidVStumpModePrefix(roomName[0]))
		{
			return roomName[1] == virtualStumpRoomPrepend[0];
		}
		return false;
	}

	public void SetVStumpRoomModePrefix(string prefix)
	{
		virtualStumpRoomModePrefix = ((prefix != null && prefix.Length == 1 && IsValidVStumpModePrefix(prefix[0])) ? prefix : "C");
	}

	public string StripVStumpRoomPrefix(string roomName)
	{
		if (string.IsNullOrEmpty(roomName) || string.IsNullOrEmpty(virtualStumpRoomPrepend))
		{
			return roomName;
		}
		int num = roomName.IndexOf(virtualStumpRoomPrepend, StringComparison.Ordinal);
		if (num < 0)
		{
			return roomName;
		}
		return roomName.Substring(num + virtualStumpRoomPrepend.Length);
	}

	public string GetVStumpRoomDisplayName(string roomName)
	{
		if (!IsVStumpRoomName(roomName))
		{
			return roomName;
		}
		return roomName[0] switch
		{
			'A' => "WEST" + roomName.Substring(1), 
			'B' => "EAST" + roomName.Substring(1), 
			_ => roomName.Substring(1), 
		};
	}

	private void Awake()
	{
		if (instance == null)
		{
			instance = this;
			hasInstance = true;
		}
		else if (instance != this)
		{
			UnityEngine.Object.Destroy(gameObject);
		}
		version = Application.version;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("==== GORILLA TAG - VERSION: " + version + ", BUILD NUMBER: " + buildCode + ", BUILD DATE: " + buildDate + " ====\n.\n");
		string[] startupFace = StartupFace;
		foreach (string text in startupFace)
		{
			stringBuilder.Append(".    ").Append(text.TrimEnd()).Append('\n');
		}
		stringBuilder.Append(".\n.\n");
		Debug.Log(stringBuilder.ToString());
		AddCrossplayPage();
		_activeOrderList = OrderList;
		defaultUpdateCooldown = updateCooldown;
	}

	private void Start()
	{
		GTDev.Log("Computer Init");
		Initialize();
	}

	public void OnEnable()
	{
		PlayFabAuthenticator playFabAuthenticator = PlayFabAuthenticator.instance;
		playFabAuthenticator.OnSafetyUpdate = (Action<bool>)Delegate.Combine(playFabAuthenticator.OnSafetyUpdate, new Action<bool>(OnSafetyUpdated));
		KIDManager.RegisterSessionUpdatedCallback_VoiceChat(SetVoiceChatBySafety);
		KIDManager.RegisterSessionUpdatedCallback_CustomUsernames(OnKIDSessionUpdated_CustomNicknames);
		GorillaSlicerSimpleManager.RegisterSliceable(this, GorillaSlicerSimpleManager.UpdateStep.Update);
		BananaMail.BananaMailStatusChange += OnBananaMailStatusChange;
	}

	public void OnDisable()
	{
		LoadingRoutine = null;
		PlayFabAuthenticator playFabAuthenticator = PlayFabAuthenticator.instance;
		playFabAuthenticator.OnSafetyUpdate = (Action<bool>)Delegate.Remove(playFabAuthenticator.OnSafetyUpdate, new Action<bool>(OnSafetyUpdated));
		KIDManager.UnregisterSessionUpdatedCallback_VoiceChat(SetVoiceChatBySafety);
		KIDManager.UnregisterSessionUpdatedCallback_CustomUsernames(OnKIDSessionUpdated_CustomNicknames);
		GorillaSlicerSimpleManager.UnregisterSliceable(this, GorillaSlicerSimpleManager.UpdateStep.Update);
		BananaMail.BananaMailStatusChange -= OnBananaMailStatusChange;
	}

	protected void OnDestroy()
	{
		if (instance == this)
		{
			hasInstance = false;
			instance = null;
		}
		KIDManager.UnregisterSessionUpdateCallback_AnyPermission(OnSessionUpdate_GorillaComputer);
		if (initialized)
		{
			GameEvents.OnGorrillaKeyboardButtonPressedEvent.RemoveListener(PressButton);
			RoomSystem.JoinedRoomEvent -= new Action(OnFirstJoinedRoom_IncrementSessionCount);
			RoomSystem.JoinedRoomEvent -= new Action(UpdateScreen);
			RoomSystem.LeftRoomEvent -= new Action(UpdateScreen);
			RoomSystem.PlayerJoinedEvent -= new Action<NetPlayer>(PlayerCountChangedCallback);
			RoomSystem.PlayerLeftEvent -= new Action<NetPlayer>(PlayerCountChangedCallback);
			LocalisationManager.UnregisterOnLanguageChanged(OnLanguageChanged_RefreshNames);
			LocalisationManager.UnregisterOnLanguageChanged(OnLanguageChanged);
		}
	}

	private void OnLanguageChanged_RefreshNames()
	{
		RefreshFunctionNames();
		UpdateGameModeText();
	}

	public void SliceUpdate()
	{
		UpdateStartupScreensaver();
		UpdateStartupScreenAnimation();
		UpdateGamesAnimation();
		UpdateSnake();
		if ((internetFailure && Time.realtimeSinceStartup < lastCheckedWifi + checkIfConnectedSeconds) || (!internetFailure && Time.realtimeSinceStartup < lastCheckedWifi + checkIfDisconnectedSeconds))
		{
			if (!internetFailure && isConnectedToMaster && Time.realtimeSinceStartup > lastUpdateTime + updateCooldown)
			{
				lastUpdateTime = Time.realtimeSinceStartup;
				UpdateScreen();
			}
			return;
		}
		lastCheckedWifi = Time.realtimeSinceStartup;
		if (!CheckInternetConnection())
		{
			string fallback = "NO WIFI OR LAN CONNECTION DETECTED.";
			string localisedText = GetLocalisedText("NO_CONNECTION", fallback, "Wifi Issue");
			UpdateFailureText(localisedText, FailureScreen.Disconnected);
			internetFailure = true;
		}
		else if (internetFailure)
		{
			internetFailure = false;
			if (generalFailureText != null)
			{
				UpdateFailureText(generalFailureText, generalFailureScreen);
				return;
			}
			RestoreFromFailureState();
			UpdateScreen();
		}
		else if (isConnectedToMaster && Time.realtimeSinceStartup > lastUpdateTime + updateCooldown)
		{
			lastUpdateTime = Time.realtimeSinceStartup;
			UpdateScreen();
		}
	}

	private void Initialize()
	{
		GameEvents.OnGorrillaKeyboardButtonPressedEvent.AddListener(PressButton);
		RoomSystem.JoinedRoomEvent += new Action(OnFirstJoinedRoom_IncrementSessionCount);
		RoomSystem.JoinedRoomEvent += new Action(UpdateScreen);
		RoomSystem.LeftRoomEvent += new Action(UpdateScreen);
		RoomSystem.PlayerJoinedEvent += new Action<NetPlayer>(PlayerCountChangedCallback);
		RoomSystem.PlayerLeftEvent += new Action<NetPlayer>(PlayerCountChangedCallback);
		LocalisationManager.RegisterOnLanguageChanged(OnLanguageChanged_RefreshNames);
		RefreshFunctionNames();
		InitializeRoomScreens();
		InitializeStrings();
		InitializeAllRoomStates();
		UpdateScreen();
		byte[] bytes = new byte[1] { Convert.ToByte(64) };
		virtualStumpRoomPrepend = Encoding.ASCII.GetString(bytes);
		initialized = true;
	}

	private void InitializeRoomScreens()
	{
		screenText.Initialize(computerScreenRenderer.materials, wrongVersionMaterial, GameEvents.ScreenTextChangedEvent, GameEvents.ScreenTextMaterialsEvent);
		functionSelectText.Initialize(computerScreenRenderer.materials, wrongVersionMaterial, GameEvents.FunctionSelectTextChangedEvent);
	}

	private void InitializeStrings()
	{
		roomToJoin = string.Empty;
		currentName = string.Empty;
		savedName = string.Empty;
	}

	private void InitializeAllRoomStates()
	{
		SwitchState(ComputerState.Startup);
		InitializeLanguageState();
		InitializeNameState();
		InitializeRoomState();
		InitializeTurnState();
		InitializeStartupState();
		InitializeQueueState();
		InitializeMicState();
		InitializeGroupState();
		InitializeVoiceState();
		InitializeAutoMuteState();
		InitializeGameMode();
		InitializeVisualsState();
		InitializeCrossplayState();
		InitializeCreditsState();
		InitializeTimeState();
		InitializeSupportState();
		InitializeTroopState();
		InitializeKIdState();
		InitializeRedeemState();
	}

	private void InitializeStartupState()
	{
	}

	public void InitializeGameMode(string gameMode)
	{
		leftHanded = PlayerPrefs.GetInt("leftHanded", 0) == 1;
		OnModeSelectButtonPress(gameMode, leftHanded);
		GameModePages.SetSelectedGameModeShared(gameMode);
		didInitializeGameMode = true;
	}

	private void InitializeGameMode()
	{
		if (!didInitializeGameMode)
		{
			sessionCount = PlayerPrefs.GetInt("sessionCount", -1);
			string text = PlayerPrefs.GetString("currentGameModePostSI");
			if (sessionCount == -1)
			{
				sessionCount = ((text.Length != 0) ? 100 : 0);
				PlayerPrefs.SetInt("sessionCount", sessionCount);
				text = GameModeType.Infection.ToString();
				PlayerPrefs.SetString("currentGameModePostSI", text);
				PlayerPrefs.Save();
			}
			GameModeType gameModeType;
			try
			{
				gameModeType = Enum.Parse<GameModeType>(text, ignoreCase: true);
			}
			catch
			{
				gameModeType = GameModeType.SuperInfect;
				text = GameModeType.SuperInfect.ToString();
			}
			if (!GameMode.GameModeZoneMapping.AllModes.Contains(gameModeType) || gameModeType == GameModeType.None || gameModeType == GameModeType.Count)
			{
				GTDev.Log("[GT/GorillaComputer]  InitializeGameMode: Falling back to default game mode " + $"\"{GameModeType.SuperInfect}\" because stored game mode \"{gameModeType}\" is not available in any zone.");
				PlayerPrefs.SetString("currentGameModePostSI", GameModeType.SuperInfect.ToString());
				PlayerPrefs.Save();
				text = GameModeType.SuperInfect.ToString();
			}
			leftHanded = PlayerPrefs.GetInt("leftHanded", 0) == 1;
			OnModeSelectButtonPress(text, leftHanded);
			GameModePages.SetSelectedGameModeShared(text);
		}
	}

	private bool CheckInternetConnection()
	{
		return Application.internetReachability != NetworkReachability.NotReachable;
	}

	public void OnConnectedToMasterStuff()
	{
		if (!isConnectedToMaster)
		{
			isConnectedToMaster = true;
			GorillaServer.Instance.ReturnCurrentVersion(new ReturnCurrentVersionRequest
			{
				CurrentVersion = NetworkSystemConfig.AppVersionStripped,
				UpdatedSynchTest = includeUpdatedServerSynchTest
			}, OnReturnCurrentVersion, OnErrorShared);
			if (startupMillis == 0L && !tryGetTimeAgain)
			{
				GetCurrentTime();
			}
			bool safety = PlayFabAuthenticator.instance.GetSafety();
			if (!KIDManager.KidEnabledAndReady && !KIDManager.HasSession)
			{
				SetComputerSettingsBySafety(safety, new ComputerState[4]
				{
					ComputerState.Voice,
					ComputerState.AutoMute,
					ComputerState.Name,
					ComputerState.Group
				}, shouldHide: false);
			}
		}
	}

	private void OnReturnCurrentVersion(ExecuteFunctionResult result)
	{
		JsonObject jsonObject = (JsonObject)result.FunctionResult;
		if (jsonObject != null)
		{
			if (jsonObject.TryGetValue("SynchTime", out var value))
			{
				GTDev.Log("message value is: " + (string)value);
			}
			if (jsonObject.TryGetValue("Fail", out value) && (bool)value)
			{
				GeneralFailureMessage(versionMismatch, FailureScreen.VersionMismatch);
				return;
			}
			if (jsonObject.TryGetValue("ResultCode", out value) && (ulong)value != 0L)
			{
				GeneralFailureMessage(versionMismatch, FailureScreen.VersionMismatch);
				return;
			}
			if (jsonObject.TryGetValue("QueueStats", out value))
			{
				JsonObject jsonObject2 = (JsonObject)value;
				GTDev.Log("QueueStats: " + jsonObject2);
				if (jsonObject2.TryGetValue("TopTroops", out value))
				{
					topTroops.Clear();
					foreach (object item in (JsonArray)value)
					{
						topTroops.Add(item.ToString());
					}
				}
				if (jsonObject2.TryGetValue("TopVstumpMapIds", out value))
				{
					topVstumpMaps.Clear();
					foreach (object item2 in (JsonArray)value)
					{
						topVstumpMaps.Add(item2.ToString());
					}
				}
			}
			if (jsonObject.TryGetValue("BannedUsers", out value))
			{
				usersBanned = int.Parse((string)value);
			}
			UpdateScreen();
		}
		else
		{
			GeneralFailureMessage(versionMismatch, FailureScreen.VersionMismatch);
		}
	}

	public void PressButton(GorillaKeyboardBindings buttonPressed)
	{
		if (screenText.IsFailed)
		{
			return;
		}
		lastKeyPressTime = Time.time;
		nameCheckRateLimited = false;
		if ((buttonPressed == GorillaKeyboardBindings.none || buttonPressed == GorillaKeyboardBindings.messages) && currentState != ComputerState.Snake && currentState != ComputerState.BananaWars && currentState != ComputerState.Games)
		{
			ProcessMessagesKey();
			return;
		}
		if (currentState == ComputerState.Messages)
		{
			ProcessMessagesState(buttonPressed);
			UpdateScreen();
			return;
		}
		if (currentState == ComputerState.Startup)
		{
			if ((buttonPressed != GorillaKeyboardBindings.delete || !TryToggleStartupRoomCode()) && (buttonPressed != GorillaKeyboardBindings.P || !TryCycleStartupArt()))
			{
				ProcessStartupState(buttonPressed);
				UpdateScreen();
			}
			return;
		}
		if (currentState == ComputerState.Snake)
		{
			ProcessSnakeState(buttonPressed);
			UpdateScreen();
			return;
		}
		if (currentState == ComputerState.BananaWars)
		{
			ProcessBananaWarsState(buttonPressed);
			UpdateScreen();
			return;
		}
		if (currentState == ComputerState.Games)
		{
			ProcessGamesState(buttonPressed);
			UpdateScreen();
			return;
		}
		if (currentState != ComputerState.Room)
		{
			ResetGamesSecretCode();
		}
		RequestTroopPopulation();
		bool flag = true;
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.up:
			flag = false;
			DecreaseState();
			break;
		case GorillaKeyboardBindings.down:
			flag = false;
			IncreaseState();
			break;
		}
		if (flag)
		{
			switch (currentState)
			{
			case ComputerState.Language:
				ProcessLanguageState(buttonPressed);
				break;
			case ComputerState.Room:
				ProcessRoomState(buttonPressed);
				break;
			case ComputerState.Name:
				ProcessNameState(buttonPressed);
				break;
			case ComputerState.Turn:
				ProcessTurnState(buttonPressed);
				break;
			case ComputerState.Mic:
				ProcessMicState(buttonPressed);
				break;
			case ComputerState.Queue:
				ProcessQueueState(buttonPressed);
				break;
			case ComputerState.Group:
				ProcessGroupState(buttonPressed);
				break;
			case ComputerState.Voice:
				ProcessVoiceState(buttonPressed);
				break;
			case ComputerState.AutoMute:
				ProcessAutoMuteState(buttonPressed);
				break;
			case ComputerState.Credits:
				ProcessCreditsState(buttonPressed);
				break;
			case ComputerState.Support:
				ProcessSupportState(buttonPressed);
				break;
			case ComputerState.Visuals:
				ProcessVisualsState(buttonPressed);
				break;
			case ComputerState.Crossplay:
				ProcessCrossplayState(buttonPressed);
				break;
			case ComputerState.NameWarning:
				ProcessNameWarningState(buttonPressed);
				break;
			case ComputerState.Troop:
				ProcessTroopState(buttonPressed);
				break;
			case ComputerState.KID:
				ProcessKIdState(buttonPressed);
				break;
			case ComputerState.Redemption:
				ProcessRedemptionState(buttonPressed);
				break;
			}
		}
		UpdateScreen();
	}

	public void OnModeSelectButtonPress(string gameMode, bool leftHand)
	{
		lastPressedGameMode = gameMode;
		lastPressedGameModeType = (GameModeType)GameMode.gameModeKeyByName.GetValueOrDefault(gameMode, 11);
		PlayerPrefs.SetString("currentGameModePostSI", gameMode);
		if (leftHand != leftHanded)
		{
			PlayerPrefs.SetInt("leftHanded", leftHand ? 1 : 0);
			leftHanded = leftHand;
		}
		PlayerPrefs.Save();
		if (FriendshipGroupDetection.Instance.IsInParty)
		{
			FriendshipGroupDetection.Instance.SendRequestPartyGameMode(gameMode);
		}
		else
		{
			SetGameModeWithoutButton(gameMode);
		}
	}

	public void SetGameModeWithoutButton(string gameMode)
	{
		currentGameMode.Value = gameMode;
		UpdateGameModeText();
		PhotonNetworkController.Instance.UpdateTriggerScreens();
	}

	public void CompQueueUnlockButtonPress()
	{
		allowedInCompetitive = true;
		PlayerPrefs.SetInt("allowedInCompetitive", 1);
		PlayerPrefs.Save();
		if (RankedProgressionManager.Instance != null)
		{
			RankedProgressionManager.Instance.RequestUnlockCompetitiveQueue(unlock: true);
		}
	}

	private void SwitchState(ComputerState newState, bool clearStack = true)
	{
		if (currentComputerState == ComputerState.Mic && currentComputerState != newState)
		{
			updateCooldown = defaultUpdateCooldown;
		}
		else if (newState == ComputerState.Mic)
		{
			updateCooldown = micUpdateCooldown;
		}
		if (previousComputerState != currentComputerState)
		{
			previousComputerState = currentComputerState;
		}
		currentComputerState = newState;
		startupShowRoomCode = false;
		if (LoadingRoutine != null)
		{
			StopCoroutine(LoadingRoutine);
			LoadingRoutine = null;
		}
		if (clearStack)
		{
			stateStack.Clear();
		}
		stateStack.Push(newState);
	}

	private void PopState()
	{
		currentComputerState = previousComputerState;
		startupShowRoomCode = false;
		if (stateStack.Count <= 1)
		{
			Debug.LogError("Can't pop into an empty stack");
			return;
		}
		stateStack.Pop();
		UpdateScreen();
	}

	private void SwitchToLoadingState()
	{
		SwitchState(ComputerState.Loading, clearStack: false);
	}

	private void ProcessStartupState(GorillaKeyboardBindings buttonPressed)
	{
		SwitchState(GetState(currentStateIndex));
	}

	public void JoinDefaultQueue()
	{
		JoinQueue("DEFAULT");
	}

	private bool IsValidTroopName(string troop)
	{
		if (!string.IsNullOrEmpty(troop) && troop.Length <= 12)
		{
			if (!allowedInCompetitive)
			{
				return troop != "COMPETITIVE";
			}
			return true;
		}
		return false;
	}

	private string GetQueueNameForTroop(string troop)
	{
		return troop;
	}

	public void UpdateScreen()
	{
		if (NetworkSystem.Instance != null && !NetworkSystem.Instance.WrongVersion)
		{
			UpdateFunctionScreen();
			switch (currentState)
			{
			case ComputerState.Startup:
				StartupScreen();
				break;
			case ComputerState.Language:
				LanguageScreen();
				break;
			case ComputerState.Room:
				RoomScreen();
				break;
			case ComputerState.Name:
				NameScreen();
				break;
			case ComputerState.Turn:
				TurnScreen();
				break;
			case ComputerState.Queue:
				QueueScreen();
				break;
			case ComputerState.Mic:
				MicScreen();
				break;
			case ComputerState.Group:
				GroupScreen();
				break;
			case ComputerState.Voice:
				VoiceScreen();
				break;
			case ComputerState.AutoMute:
				AutomuteScreen();
				break;
			case ComputerState.Visuals:
				VisualsScreen();
				break;
			case ComputerState.Crossplay:
				CrossplayScreen();
				break;
			case ComputerState.Credits:
				CreditsScreen();
				break;
			case ComputerState.Time:
				TimeScreen();
				break;
			case ComputerState.Support:
				SupportScreen();
				break;
			case ComputerState.NameWarning:
				NameWarningScreen();
				break;
			case ComputerState.Loading:
				LoadingScreen();
				break;
			case ComputerState.Troop:
				TroopScreen();
				break;
			case ComputerState.KID:
				KIdScreen();
				break;
			case ComputerState.Redemption:
				RedemptionScreen();
				break;
			case ComputerState.Snake:
				SnakeScreen();
				break;
			case ComputerState.Messages:
				MessagesScreen();
				break;
			case ComputerState.BananaWars:
				BananaWarsScreen();
				break;
			case ComputerState.Games:
				GamesScreen();
				break;
			}
		}
		UpdateGameModeText();
		UpdateKeyLabelColors();
	}

	private void LoadingScreen()
	{
		string result;
		if (LoadingRoutine == null)
		{
			string fallback = "LOADING";
			result = GetLocalisedText("LOADING_SCREEN", fallback, "Loading Screen").TrimEnd('.', '…', ' ');
			LoadingRoutine = StartCoroutine(LoadingScreenLocal());
		}
		IEnumerator LoadingScreenLocal()
		{
			int dotsCount = 0;
			while (currentState == ComputerState.Loading)
			{
				dotsCount = dotsCount % 3 + 1;
				screenText.Set(result);
				for (int i = 0; i < dotsCount; i++)
				{
					screenText.Append(". ");
				}
				yield return waitLoadingDotStep;
			}
			LoadingRoutine = null;
		}
	}

	private void LimitedOnlineFunctionalityScreen()
	{
		string fallback = "NOT AVAILABLE IN RANKED PLAY";
		string localisedText = GetLocalisedText("LIMITED_ONLINE_FUNC", fallback, "Limited Functionality Screen");
		screenText.Set(localisedText);
	}

	private void NameCheckRateLimitedMessage()
	{
		string fallback = "\n\nTOO MANY NAME CHECKS!\nWAIT A MINUTE AND TRY AGAIN.";
		string localisedText = GetLocalisedText("NAME_CHECK_RATE_LIMITED", fallback, "Name Check Rate Limited");
		screenText.Append(localisedText);
	}

	private void UpdateGameModeText()
	{
		string fallback = "CURRENT MODE";
		string localisedText = GetLocalisedText("CURRENT_MODE", fallback, "Limited Functionality Screen");
		string text2;
		if (!NetworkSystem.Instance.InRoom || GorillaGameManager.instance == null)
		{
			string text = localisedText;
			fallback = "-NOT IN ROOM-";
			localisedText = GetLocalisedText("NOT_IN_ROOM", fallback, "Limited Functionality Screen");
			text2 = text + localisedText;
		}
		else
		{
			text2 = localisedText + "\n" + GorillaGameManager.instance.GameModeName();
		}
		if (currentGameModeText.Value != text2)
		{
			currentGameModeText.Value = text2;
		}
	}

	private void UpdateFunctionScreen()
	{
		int stateIndex = GetStateIndex(currentState);
		if (functionListTextDirty || stateIndex != functionListTextIndex || MaxVisibleFunctions != functionListTextMaxVisible)
		{
			functionListTextDirty = false;
			functionListTextIndex = stateIndex;
			functionListTextMaxVisible = MaxVisibleFunctions;
			functionSelectText.Set(GetOrderListForScreen(currentState));
		}
	}

	private void CheckAutoBanListForRoomName(string nameToCheck)
	{
		SwitchToLoadingState();
		CheckForBadRoomName(nameToCheck);
	}

	private void CheckAutoBanListForPlayerName(string nameToCheck)
	{
		SwitchToLoadingState();
		CheckForBadPlayerName(nameToCheck);
	}

	private void CheckAutoBanListForTroopName(string nameToCheck)
	{
		if (IsValidTroopName(troopToJoin))
		{
			SwitchToLoadingState();
			CheckForBadTroopName(nameToCheck);
		}
	}

	private void CheckForBadRoomName(string nameToCheck)
	{
		GorillaServer.Instance.CheckForBadName(new CheckForBadNameRequest
		{
			name = nameToCheck,
			forRoom = true,
			forTroop = false
		}, OnRoomNameChecked, OnErrorNameCheck);
	}

	private void CheckForBadPlayerName(string nameToCheck)
	{
		GorillaServer.Instance.CheckForBadName(new CheckForBadNameRequest
		{
			name = nameToCheck,
			forRoom = false,
			forTroop = false
		}, OnPlayerNameChecked, OnErrorNameCheck);
	}

	private void CheckForBadTroopName(string nameToCheck)
	{
		GorillaServer.Instance.CheckForBadName(new CheckForBadNameRequest
		{
			name = nameToCheck,
			forRoom = false,
			forTroop = true
		}, OnTroopNameChecked, OnErrorNameCheck);
	}

	private void OnRoomNameChecked(ExecuteFunctionResult result)
	{
		if (((JsonObject)result.FunctionResult).TryGetValue("result", out var value))
		{
			switch ((NameCheckResult)int.Parse(value.ToString()))
			{
			case NameCheckResult.Success:
				if (FriendshipGroupDetection.Instance.IsInParty && !FriendshipGroupDetection.Instance.IsPartyWithinCollider(friendJoinCollider))
				{
					FriendshipGroupDetection.Instance.LeaveParty();
				}
				if (playerInVirtualStump)
				{
					if (CustomMapManager.IsInFeaturedMode())
					{
						CustomMapManager.PrepareFeaturedMapReloadOnRoomChange();
					}
					CustomMapManager.UnloadMap(returnToSinglePlayerIfInPublic: false);
				}
				networkController.AttemptToJoinSpecificRoom(roomToJoin, FriendshipGroupDetection.Instance.IsInParty ? JoinType.ForceJoinWithParty : JoinType.Solo);
				break;
			case NameCheckResult.Warning:
				roomToJoin = "";
				roomToJoin += (playerInVirtualStump ? VStumpRoomFullPrepend : "");
				SwitchToWarningState();
				break;
			case NameCheckResult.Ban:
				roomToJoin = "";
				roomToJoin += (playerInVirtualStump ? VStumpRoomFullPrepend : "");
				GorillaGameManager.ForceStopGame_DisconnectAndDestroy();
				break;
			}
		}
		if (currentState == ComputerState.Loading)
		{
			PopState();
		}
	}

	private void OnPlayerNameChecked(ExecuteFunctionResult result)
	{
		if (((JsonObject)result.FunctionResult).TryGetValue("result", out var value))
		{
			switch ((NameCheckResult)int.Parse(value.ToString()))
			{
			case NameCheckResult.Success:
				NetworkSystem.Instance.SetMyNickName(currentName);
				CustomMapsTerminal.RequestDriverNickNameRefresh();
				break;
			case NameCheckResult.Warning:
				NetworkSystem.Instance.SetMyNickName("gorilla");
				CustomMapsTerminal.RequestDriverNickNameRefresh();
				currentName = "gorilla";
				SwitchToWarningState();
				break;
			case NameCheckResult.Ban:
				NetworkSystem.Instance.SetMyNickName("gorilla");
				CustomMapsTerminal.RequestDriverNickNameRefresh();
				currentName = "gorilla";
				GorillaGameManager.ForceStopGame_DisconnectAndDestroy();
				break;
			}
		}
		SetLocalNameTagText(currentName);
		savedName = currentName;
		PlayerPrefs.SetString("playerName", currentName);
		PlayerPrefs.Save();
		if (NetworkSystem.Instance.InRoom)
		{
			GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, redValue, greenValue, blueValue);
		}
		if (currentState == ComputerState.Loading)
		{
			PopState();
		}
	}

	private void OnTroopNameChecked(ExecuteFunctionResult result)
	{
		if (((JsonObject)result.FunctionResult).TryGetValue("result", out var value))
		{
			switch ((NameCheckResult)int.Parse(value.ToString()))
			{
			case NameCheckResult.Success:
				JoinTroop(troopToJoin);
				break;
			case NameCheckResult.Warning:
				troopToJoin = string.Empty;
				SwitchToWarningState();
				break;
			case NameCheckResult.Ban:
				troopToJoin = string.Empty;
				GorillaGameManager.ForceStopGame_DisconnectAndDestroy();
				break;
			}
		}
		if (currentState == ComputerState.Loading)
		{
			PopState();
		}
	}

	private void OnErrorNameCheck(PlayFabError error)
	{
		nameCheckRateLimited = IsNameCheckRateLimited(error);
		if (currentState == ComputerState.Loading)
		{
			PopState();
		}
		OnErrorShared(error);
	}

	private static bool IsNameCheckRateLimited(PlayFabError error)
	{
		if (error.ErrorMessage != null)
		{
			return error.ErrorMessage.Contains("HTTP status TooManyRequests");
		}
		return false;
	}

	public bool CheckAutoBanListForName(string nameToCheck)
	{
		nameToCheck = nameToCheck.ToLower();
		nameToCheck = new string(Array.FindAll(nameToCheck.ToCharArray(), (char c) => char.IsLetterOrDigit(c)));
		string[] array = anywhereTwoWeek;
		foreach (string value in array)
		{
			if (nameToCheck.IndexOf(value) >= 0)
			{
				return false;
			}
		}
		array = anywhereOneWeek;
		foreach (string value2 in array)
		{
			if (nameToCheck.IndexOf(value2) >= 0 && !nameToCheck.Contains("fagol"))
			{
				return false;
			}
		}
		array = exactOneWeek;
		for (int num = 0; num < array.Length; num++)
		{
			if (array[num] == nameToCheck)
			{
				return false;
			}
		}
		return true;
	}

	public void UpdateFailureText(string failMessage, FailureScreen kind = FailureScreen.Error)
	{
		GorillaScoreboardTotalUpdater.instance.SetOfflineFailureText(failMessage);
		PhotonNetworkController.Instance.UpdateTriggerScreens();
		Material material = ((kind == FailureScreen.Error) ? null : disconnectedMaterial);
		screenText.EnableFailedState(BuildFailureScreen(failMessage, kind == FailureScreen.Disconnected), material);
		functionSelectText.EnableFailedState(failMessage, material);
		UpdateKeyLabelColors();
	}

	private void RestoreFromFailureState()
	{
		GorillaScoreboardTotalUpdater.instance.ClearOfflineFailureText();
		PhotonNetworkController.Instance.UpdateTriggerScreens();
		screenText.DisableFailedState();
		functionSelectText.DisableFailedState();
	}

	public void GeneralFailureMessage(string failMessage, FailureScreen kind = FailureScreen.Error)
	{
		generalFailureText = failMessage;
		generalFailureScreen = kind;
		isConnectedToMaster = false;
		NetworkSystem.Instance.SetWrongVersion();
		UpdateFailureText(failMessage, kind);
		UpdateScreen();
	}

	private static void OnErrorShared(PlayFabError error)
	{
		if (error.Error == PlayFabErrorCode.NotAuthenticated)
		{
			PlayFabAuthenticator.instance.AuthenticateWithPlayFab();
		}
		else if (error.Error == PlayFabErrorCode.AccountBanned)
		{
			GorillaGameManager.ForceStopGame_DisconnectAndDestroy();
		}
		if (error.ErrorMessage == "The account making this request is currently banned")
		{
			using (Dictionary<string, List<string>>.Enumerator enumerator = error.ErrorDetails.GetEnumerator())
			{
				if (enumerator.MoveNext())
				{
					KeyValuePair<string, List<string>> current = enumerator.Current;
					if (current.Value[0] != "Indefinite")
					{
						instance.GeneralFailureMessage("YOUR ACCOUNT " + PlayFabAuthenticator.instance.GetPlayFabPlayerId() + " HAS BEEN BANNED. YOU WILL NOT BE ABLE TO PLAY UNTIL THE BAN EXPIRES.\nREASON: " + current.Key + "\nHOURS LEFT: " + (int)((DateTime.Parse(current.Value[0]) - DateTime.UtcNow).TotalHours + 1.0));
					}
					else
					{
						instance.GeneralFailureMessage("YOUR ACCOUNT " + PlayFabAuthenticator.instance.GetPlayFabPlayerId() + " HAS BEEN BANNED INDEFINITELY.\nREASON: " + current.Key);
					}
				}
				return;
			}
		}
		if (!(error.ErrorMessage == "The IP making this request is currently banned"))
		{
			return;
		}
		using Dictionary<string, List<string>>.Enumerator enumerator = error.ErrorDetails.GetEnumerator();
		if (enumerator.MoveNext())
		{
			KeyValuePair<string, List<string>> current2 = enumerator.Current;
			if (current2.Value[0] != "Indefinite")
			{
				instance.GeneralFailureMessage("THIS IP HAS BEEN BANNED. YOU WILL NOT BE ABLE TO PLAY UNTIL THE BAN EXPIRES.\nREASON: " + current2.Key + "\nHOURS LEFT: " + (int)((DateTime.Parse(current2.Value[0]) - DateTime.UtcNow).TotalHours + 1.0));
			}
			else
			{
				instance.GeneralFailureMessage("THIS IP HAS BEEN BANNED INDEFINITELY.\nREASON: " + current2.Key);
			}
		}
	}

	private void DecreaseState()
	{
		int num = currentStateIndex;
		currentStateIndex--;
		if (GetState(currentStateIndex) == ComputerState.Time)
		{
			currentStateIndex--;
		}
		if (currentStateIndex < 0)
		{
			if (!LoopFunctionSelection)
			{
				currentStateIndex = num;
				return;
			}
			currentStateIndex = FunctionsCount - 1;
		}
		SwitchState(GetState(currentStateIndex));
	}

	private void IncreaseState()
	{
		int num = currentStateIndex;
		currentStateIndex++;
		if (GetState(currentStateIndex) == ComputerState.Time)
		{
			currentStateIndex++;
		}
		if (currentStateIndex >= FunctionsCount)
		{
			if (!LoopFunctionSelection)
			{
				currentStateIndex = num;
				return;
			}
			currentStateIndex = 0;
		}
		SwitchState(GetState(currentStateIndex));
	}

	public ComputerState GetState(int index)
	{
		try
		{
			return _activeOrderList[index].State;
		}
		catch
		{
			return _activeOrderList[0].State;
		}
	}

	public int GetStateIndex(ComputerState state)
	{
		for (int i = 0; i < _activeOrderList.Count; i++)
		{
			if (_activeOrderList[i].State == state)
			{
				return i;
			}
		}
		return -1;
	}

	public string GetOrderListForScreen(ComputerState currentState)
	{
		StringBuilder stringBuilder = new StringBuilder();
		int stateIndex = GetStateIndex(currentState);
		bool flag = MaxVisibleFunctions > 0 && FunctionsCount > MaxVisibleFunctions;
		int num = 0;
		int num2 = FunctionsCount;
		if (flag)
		{
			num2 = Mathf.Min(MaxVisibleFunctions, FunctionsCount);
			UpdateFunctionScrollOffset(stateIndex, num2);
			num = _functionScrollOffset;
			if (num > 0)
			{
				stringBuilder.Append(ScrollUpIndicator);
			}
			stringBuilder.Append("\n");
		}
		int num3 = num + num2 - 1;
		for (int i = num; i <= num3; i++)
		{
			stringBuilder.Append(FunctionNames[i]);
			if (i == stateIndex)
			{
				stringBuilder.Append(Pointer);
			}
			if (i < num3)
			{
				stringBuilder.Append("\n");
			}
		}
		if (flag && num3 < FunctionsCount - 1)
		{
			stringBuilder.Append("\n").Append(ScrollDownIndicator);
		}
		return stringBuilder.ToString();
	}

	private void UpdateFunctionScrollOffset(int currentIndex, int visibleCount)
	{
		if (currentIndex < 0)
		{
			currentIndex = 0;
		}
		if (currentIndex < _functionScrollOffset)
		{
			_functionScrollOffset = currentIndex;
		}
		else if (currentIndex >= _functionScrollOffset + visibleCount)
		{
			_functionScrollOffset = currentIndex - visibleCount + 1;
		}
		_functionScrollOffset = Mathf.Clamp(_functionScrollOffset, 0, FunctionsCount - visibleCount);
	}

	private void GetCurrentTime()
	{
		tryGetTimeAgain = true;
		PlayFabClientAPI.GetTime(new GetTimeRequest(), OnGetTimeSuccess, OnGetTimeFailure);
	}

	private void OnGetTimeSuccess(GetTimeResult result)
	{
		startupMillis = (long)(TimeSpan.FromTicks(result.Time.Ticks).TotalMilliseconds - (double)(Time.realtimeSinceStartup * 1000f));
		startupTime = result.Time - TimeSpan.FromSeconds(Time.realtimeSinceStartup);
		OnServerTimeUpdated?.Invoke();
	}

	private void OnGetTimeFailure(PlayFabError error)
	{
		startupMillis = (long)(TimeSpan.FromTicks(DateTime.UtcNow.Ticks).TotalMilliseconds - (double)(Time.realtimeSinceStartup * 1000f));
		startupTime = DateTime.UtcNow - TimeSpan.FromSeconds(Time.realtimeSinceStartup);
		OnServerTimeUpdated?.Invoke();
		if (error.Error == PlayFabErrorCode.NotAuthenticated)
		{
			PlayFabAuthenticator.instance.AuthenticateWithPlayFab();
		}
		else if (error.Error == PlayFabErrorCode.AccountBanned)
		{
			GorillaGameManager.ForceStopGame_DisconnectAndDestroy();
		}
	}

	private void PlayerCountChangedCallback(NetPlayer player)
	{
		UpdateScreen();
	}

	private static void OnFirstJoinedRoom_IncrementSessionCount()
	{
		RoomSystem.JoinedRoomEvent -= new Action(OnFirstJoinedRoom_IncrementSessionCount);
		sessionCount++;
		PlayerPrefs.SetInt("sessionCount", sessionCount);
		PlayerPrefs.Save();
	}

	private void OnSafetyUpdated(bool isSafety)
	{
		if (KIDManager.CurrentSession == null)
		{
			InitializeVoiceState();
			RigContainer.RefreshAllRigVoices();
		}
	}

	public void SetNameBySafety(bool isSafety)
	{
		if (isSafety)
		{
			PlayerPrefs.SetString("playerNameBackup", currentName);
			currentName = "gorilla" + UnityEngine.Random.Range(0, 9999).ToString().PadLeft(4, '0');
			savedName = currentName;
			NetworkSystem.Instance.SetMyNickName(currentName);
			SetLocalNameTagText(currentName);
			PlayerPrefs.SetString("playerName", currentName);
			PlayerPrefs.Save();
			if (NetworkSystem.Instance.InRoom)
			{
				GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, redValue, greenValue, blueValue);
			}
		}
	}

	public void SetLocalNameTagText(string newName)
	{
		VRRig.LocalRig.SetNameTagText(newName);
	}

	public void SetComputerSettingsBySafety(bool isSafety, ComputerState[] toFilterOut, bool shouldHide)
	{
		_activeOrderList = OrderList;
		if (!isSafety)
		{
			_activeOrderList = OrderList;
			if (_filteredStates.Count > 0 && toFilterOut.Length != 0)
			{
				for (int i = 0; i < toFilterOut.Length; i++)
				{
					if (_filteredStates.Contains(toFilterOut[i]))
					{
						_filteredStates.Remove(toFilterOut[i]);
					}
				}
			}
		}
		else if (shouldHide)
		{
			for (int j = 0; j < toFilterOut.Length; j++)
			{
				if (!_filteredStates.Contains(toFilterOut[j]))
				{
					_filteredStates.Add(toFilterOut[j]);
				}
			}
		}
		if (_filteredStates.Count > 0)
		{
			int k = 0;
			for (int num = _activeOrderList.Count; k < num; k++)
			{
				if (_filteredStates.Contains(_activeOrderList[k].State))
				{
					_activeOrderList.RemoveAt(k);
					k--;
					num--;
				}
			}
		}
		FunctionsCount = _activeOrderList.Count;
		FunctionNames.Clear();
		functionListTextDirty = true;
		_activeOrderList.ForEach((StateOrderItem s) =>
		{
			string text = s.GetName();
			if (text.Length > highestCharacterCount)
			{
				highestCharacterCount = text.Length;
			}
			FunctionNames.Add(text);
		});
		for (int num2 = 0; num2 < FunctionsCount; num2++)
		{
			int num3 = highestCharacterCount - FunctionNames[num2].Length;
			for (int num4 = 0; num4 < num3; num4++)
			{
				FunctionNames[num2] += " ";
			}
		}
		UpdateScreen();
	}

	public void KID_SetVoiceChatSettingOnStart(bool voiceChatEnabled, Permission.ManagedByEnum managedBy, bool hasOptedInPreviously)
	{
		if (managedBy != Permission.ManagedByEnum.PROHIBITED)
		{
			SetVoice(voiceChatEnabled, !hasOptedInPreviously);
		}
	}

	private void SetVoice(bool setting, bool saveSetting = true)
	{
		voiceChatOn = (setting ? "TRUE" : "FALSE");
		if (setting && !KIDManager.CheckFeatureOptIn(EKIDFeatures.Voice_Chat).hasOptedInPreviously)
		{
			KIDManager.SetFeatureOptIn(EKIDFeatures.Voice_Chat, optedIn: true);
			KIDManager.SendOptInPermissions();
		}
		if (saveSetting)
		{
			PlayerPrefs.SetString("voiceChatOn", voiceChatOn);
			PlayerPrefs.Save();
		}
	}

	public bool CheckVoiceChatEnabled()
	{
		return voiceChatOn == "TRUE";
	}

	private void SetVoiceChatBySafety(bool voiceChatEnabled, Permission.ManagedByEnum managedBy)
	{
		bool isSafety = !voiceChatEnabled;
		SetComputerSettingsBySafety(isSafety, new ComputerState[3]
		{
			ComputerState.Voice,
			ComputerState.AutoMute,
			ComputerState.Mic
		}, shouldHide: false);
		string value = PlayerPrefs.GetString("voiceChatOn", "");
		if (KIDManager.KidEnabledAndReady)
		{
			Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Voice_Chat);
			if (permissionDataByFeature != null)
			{
				(bool, bool) tuple = KIDManager.CheckFeatureOptIn(EKIDFeatures.Voice_Chat, permissionDataByFeature);
				if (tuple.Item1 && !tuple.Item2)
				{
					value = "FALSE";
				}
			}
			else
			{
				Debug.LogErrorFormat("[KID] Could not find permission data for [" + EKIDFeatures.Voice_Chat.ToStandardisedString() + "]");
			}
		}
		switch (managedBy)
		{
		case Permission.ManagedByEnum.GUARDIAN:
			if (KIDManager.GetPermissionDataByFeature(EKIDFeatures.Voice_Chat).Enabled)
			{
				if (string.IsNullOrEmpty(value))
				{
					voiceChatOn = "TRUE";
				}
				else
				{
					voiceChatOn = value;
				}
			}
			else
			{
				voiceChatOn = "FALSE";
			}
			break;
		case Permission.ManagedByEnum.PROHIBITED:
			voiceChatOn = "FALSE";
			break;
		case Permission.ManagedByEnum.PLAYER:
			if (string.IsNullOrEmpty(value))
			{
				voiceChatOn = (voiceChatEnabled ? "TRUE" : "FALSE");
			}
			else
			{
				voiceChatOn = value;
			}
			break;
		}
		RigContainer.RefreshAllRigVoices();
		GTDev.Log("[KID] On Session Update - Voice Chat Permission changed - Has enabled voiceChat? [" + voiceChatEnabled + "]");
	}

	public void SetNametagSetting(bool setting, Permission.ManagedByEnum managedBy, bool hasOptedInPreviously)
	{
		switch (managedBy)
		{
		case Permission.ManagedByEnum.PROHIBITED:
			break;
		case Permission.ManagedByEnum.GUARDIAN:
		{
			int num = PlayerPrefs.GetInt(NameTagPlayerPref, 1);
			setting = setting && num == 1;
			UpdateNametagSetting(setting, saveSetting: false);
			break;
		}
		default:
			setting = PlayerPrefs.GetInt(NameTagPlayerPref, setting ? 1 : 0) == 1;
			UpdateNametagSetting(setting, !hasOptedInPreviously & setting);
			break;
		}
	}

	public static void RegisterOnNametagSettingChanged(Action<bool> callback)
	{
		onNametagSettingChangedAction = (Action<bool>)Delegate.Combine(onNametagSettingChangedAction, callback);
	}

	public static void UnregisterOnNametagSettingChanged(Action<bool> callback)
	{
		onNametagSettingChangedAction = (Action<bool>)Delegate.Remove(onNametagSettingChangedAction, callback);
	}

	private void UpdateNametagSetting(bool newSettingValue, bool saveSetting = true)
	{
		if (newSettingValue)
		{
			KIDManager.SetFeatureOptIn(EKIDFeatures.Custom_Nametags, optedIn: true);
		}
		NametagsEnabled = newSettingValue;
		NetworkSystem.Instance.SetMyNickName(NametagsEnabled ? savedName : NetworkSystem.Instance.GetMyDefaultName());
		if (NetworkSystem.Instance.InRoom)
		{
			GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, redValue, greenValue, blueValue);
		}
		onNametagSettingChangedAction?.Invoke(NametagsEnabled);
		if (saveSetting)
		{
			int value = (NametagsEnabled ? 1 : 0);
			PlayerPrefs.SetInt(NameTagPlayerPref, value);
			PlayerPrefs.Save();
		}
	}

	public void SetInVirtualStump(bool inVirtualStump)
	{
		GrowingSnowballThrowable.ForceAOEEnabled = inVirtualStump;
		playerInVirtualStump = inVirtualStump;
		roomToJoin = (playerInVirtualStump ? (VStumpRoomFullPrepend + roomToJoin) : StripVStumpRoomPrefix(roomToJoin));
	}

	public bool IsPlayerInVirtualStump()
	{
		return playerInVirtualStump;
	}

	public void SetLimitOnlineScreens(bool isLimited)
	{
		limitOnlineScreens = isLimited;
		UpdateScreen();
	}

	private bool TryEnterGamesSecretCode(GorillaKeyboardBindings buttonPressed)
	{
		bool flag = false;
		for (int i = 0; i < GamesSecretCodes.Length; i++)
		{
			GorillaKeyboardBindings[] array = GamesSecretCodes[i];
			if (buttonPressed != array[_gamesSecretCodeProgress[i]])
			{
				_gamesSecretCodeProgress[i] = ((buttonPressed == array[0]) ? 1 : 0);
				continue;
			}
			_gamesSecretCodeProgress[i]++;
			if (_gamesSecretCodeProgress[i] == array.Length)
			{
				flag = true;
			}
		}
		if (!flag)
		{
			return false;
		}
		ResetGamesSecretCode();
		SwitchState(ComputerState.Games);
		PlaySnakeSound(SnakeOpenClip);
		return true;
	}

	private void ResetGamesSecretCode()
	{
		for (int i = 0; i < _gamesSecretCodeProgress.Length; i++)
		{
			_gamesSecretCodeProgress[i] = 0;
		}
	}

	private void ProcessGamesState(GorillaKeyboardBindings buttonPressed)
	{
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.one:
			OpenSnake();
			break;
		case GorillaKeyboardBindings.two:
			OpenBananaWars();
			break;
		case GorillaKeyboardBindings.delete:
			SwitchState(GetState(currentStateIndex));
			break;
		}
	}

	private void GamesScreen()
	{
		for (int i = 0; i < _gamesRows.Length; i++)
		{
			_gamesRows[i] = string.Empty;
		}
		_gamesHighlights.Clear();
		SetGamesRowCentered(1, "PICK A GAME!");
		_gamesHighlights.Add((1, 15, 12));
		SetGamesEntry(3, 1, "SNEK", "BEST " + Mathf.Max(0, PlayerPrefs.GetInt(SnakeBestScorePrefs[0], 0)), "EAT THE PELLETS, DON'T CRASH", isNew: false);
		SetGamesEntry(6, 2, "BANANA WARS", "BEST " + Mathf.Max(0, PlayerPrefs.GetInt("bananaWarsBestScore", 0)) + "/100", "BUY LOW, SELL HIGH, BEAT THE DEBT", isNew: true);
		SetGamesRowCentered(11, "PRESS 1 OR 2 TO PLAY");
		int num = 11;
		_gamesHighlights.Add((11, num + 6, 1));
		_gamesHighlights.Add((11, num + 11, 1));
		_gamesScreen.Clear();
		_gamesScreen.Append('#');
		AppendColored(_gamesScreen, " MONKE GAMES ", OptionTextHighlightColor);
		_gamesScreen.Append('#', 43 - " MONKE GAMES ".Length);
		for (int j = 0; j < 13; j++)
		{
			_gamesScreen.Append('\n');
			_gamesScreen.Append('#');
			AppendGamesRow(j);
			_gamesScreen.Append('#');
		}
		_gamesScreen.Append('\n');
		_gamesScreen.Append('#', 43 - " DELETE: LEAVE ".Length);
		_gamesScreen.Append(" DELETE: LEAVE ");
		_gamesScreen.Append('#');
		screenText.Set(_gamesScreen.ToString());
	}

	private void SetGamesEntry(int row, int key, string name, string best, string description, bool isNew)
	{
		string text = string.Empty;
		if (isNew)
		{
			_gamesShownNewTag = IsGamesNewTagVisible();
			text = (_gamesShownNewTag ? "* NEW * " : new string(' ', "* NEW * ".Length));
		}
		string text2 = " " + key + ") " + text + name;
		_gamesRows[row] = text2 + new string(' ', Mathf.Max(1, 41 - text2.Length - best.Length)) + best;
		_gamesHighlights.Add((row, 1, 1));
		if (isNew && _gamesShownNewTag)
		{
			_gamesHighlights.Add((row, 4, "* NEW * ".Length - 1));
		}
		_gamesRows[row + 1] = "    " + description;
	}

	private static bool IsGamesNewTagVisible()
	{
		return Time.time % 1f < 0.6f;
	}

	private void UpdateGamesAnimation()
	{
		if (currentState == ComputerState.Games && IsGamesNewTagVisible() != _gamesShownNewTag)
		{
			UpdateScreen();
		}
	}

	private void SetGamesRowCentered(int row, string text)
	{
		_gamesRows[row] = new string(' ', Mathf.Max(0, (42 - text.Length) / 2)) + text;
	}

	private void AppendGamesRow(int row)
	{
		string text = _gamesRows[row];
		if (text.Length > 42)
		{
			text = text.Substring(0, 42);
		}
		text = text.PadRight(42);
		int num = 0;
		foreach (var (num2, num3, num4) in _gamesHighlights)
		{
			if (num2 == row && num3 >= num && num3 + num4 <= text.Length)
			{
				_gamesScreen.Append(text, num, num3 - num);
				AppendColored(_gamesScreen, text.Substring(num3, num4), OptionTextHighlightColor);
				num = num3 + num4;
			}
		}
		_gamesScreen.Append(text, num, text.Length - num);
	}

	private void InitializeGroupState()
	{
		groupMapJoin = PlayerPrefs.GetString("groupMapJoin", "FOREST");
		groupMapJoinIndex = PlayerPrefs.GetInt("groupMapJoinIndex", 0);
		allowedMapsToJoin = friendJoinCollider.myAllowedMapsToJoin;
	}

	public void RegisterPrimaryJoinTrigger(GorillaNetworkJoinTrigger trigger)
	{
		primaryTriggersByZone[trigger.networkZone] = trigger;
	}

	private GorillaNetworkJoinTrigger GetSelectedMapJoinTrigger()
	{
		string text = groupMapJoin.ToLowerInvariant();
		if (Array.IndexOf(allowedMapsToJoin, text) < 0)
		{
			text = allowedMapsToJoin[Mathf.Min(allowedMapsToJoin.Length - 1, groupMapJoinIndex)];
		}
		primaryTriggersByZone.TryGetValue(text, out var value);
		return value;
	}

	public GorillaNetworkJoinTrigger GetJoinTriggerForZone(string zone)
	{
		primaryTriggersByZone.TryGetValue(zone, out var value);
		return value;
	}

	public GorillaNetworkJoinTrigger GetJoinTriggerFromFullGameModeString(string gameModeString)
	{
		return GetJoinTriggerForZone(GameModeString.ZoneFromPropertyString(gameModeString));
	}

	public void OnGroupJoinButtonPress(int mapJoinIndex, GorillaFriendCollider chosenFriendJoinCollider)
	{
		GTDev.Log("On Group button press. Map:" + mapJoinIndex + " - collider: " + chosenFriendJoinCollider.name);
		if (mapJoinIndex >= allowedMapsToJoin.Length)
		{
			roomNotAllowed = true;
			currentStateIndex = 0;
			SwitchState(GetState(currentStateIndex));
			return;
		}
		GorillaNetworkJoinTrigger selectedMapJoinTrigger = GetSelectedMapJoinTrigger();
		if (FriendshipGroupDetection.Instance.IsInParty)
		{
			if (selectedMapJoinTrigger != null && selectedMapJoinTrigger.CanPartyJoin())
			{
				PhotonNetworkController.Instance.AttemptToJoinPublicRoom(selectedMapJoinTrigger, JoinType.ForceJoinWithParty);
				currentStateIndex = 0;
				SwitchState(GetState(currentStateIndex));
			}
			else
			{
				UpdateScreen();
			}
		}
		else if (NetworkSystem.Instance.InRoom && NetworkSystem.Instance.SessionIsPrivate)
		{
			PhotonNetworkController.Instance.SetFriendIDList(chosenFriendJoinCollider.playerIDsCurrentlyTouching);
			GTDev.Log("Friend IDs: " + string.Join(", ", networkController.FriendIDList));
			PhotonNetworkController.Instance.shuffler = UnityEngine.Random.Range(0, 99).ToString().PadLeft(2, '0') + UnityEngine.Random.Range(0, 99999999).ToString().PadLeft(8, '0');
			PhotonNetworkController.Instance.keyStr = UnityEngine.Random.Range(0, 99999999).ToString().PadLeft(8, '0');
			RoomSystem.SendNearbyFollowCommand(chosenFriendJoinCollider, PhotonNetworkController.Instance.shuffler, PhotonNetworkController.Instance.keyStr);
			PhotonNetwork.SendAllOutgoingCommands();
			PhotonNetworkController.Instance.AttemptToJoinPublicRoom(selectedMapJoinTrigger, JoinType.JoinWithNearby);
			currentStateIndex = 0;
			SwitchState(GetState(currentStateIndex));
		}
	}

	private void ProcessGroupState(GorillaKeyboardBindings buttonPressed)
	{
		if (!limitOnlineScreens)
		{
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.one:
				SetGroupMapJoin("FOREST", 0);
				break;
			case GorillaKeyboardBindings.two:
				SetGroupMapJoin("CANYON", 1);
				break;
			case GorillaKeyboardBindings.three:
				SetGroupMapJoin("CITY", 2);
				break;
			case GorillaKeyboardBindings.enter:
				OnGroupJoinButtonPress(Mathf.Min(allowedMapsToJoin.Length - 1, groupMapJoinIndex), friendJoinCollider);
				break;
			}
			roomFull = false;
		}
	}

	private void SetGroupMapJoin(string groupMap, int groupMapIndex)
	{
		groupMapJoin = groupMap;
		groupMapJoinIndex = groupMapIndex;
		PlayerPrefs.SetString("groupMapJoin", groupMapJoin);
		PlayerPrefs.SetInt("groupMapJoinIndex", groupMapJoinIndex);
		PlayerPrefs.Save();
	}

	private void GroupScreen()
	{
		if (limitOnlineScreens)
		{
			LimitedOnlineFunctionalityScreen();
			return;
		}
		string text = "";
		string text2 = "";
		string text3 = ((allowedMapsToJoin.Length > 1) ? groupMapJoin : allowedMapsToJoin[0].ToUpper());
		string text4 = "";
		if (allowedMapsToJoin.Length > 1)
		{
			text = "\n\nUSE NUMBER KEYS TO SELECT DESTINATION\n1: FOREST, 2: CANYON, 3: CITY.";
			text2 = GetLocalisedText("GROUP_SCREEN_DESTINATIONS", text, "Groups Screen");
			text4 = HighlightNumberedEntries(HighlightNumberKeys(text2));
		}
		text = "\n\nACTIVE ZONE WILL BE:";
		text2 = GetLocalisedText("GROUP_SCREEN_ACTIVE_ZONES", text, "Groups Screen");
		string text5 = text2.TrailingSpace();
		text5 = text5 + text3 + text4;
		if (FriendshipGroupDetection.Instance.IsInParty)
		{
			GorillaNetworkJoinTrigger selectedMapJoinTrigger = GetSelectedMapJoinTrigger();
			string text6 = "";
			if (!selectedMapJoinTrigger.CanPartyJoin())
			{
				text = "\n\n<color=red>CANNOT JOIN BECAUSE YOUR GROUP IS NOT HERE</color>";
				text2 = GetLocalisedText("GROUP_SCREEN_CANNOT_JOIN", text, "Groups Screen");
				text6 = text2;
			}
			text = "PRESS ENTER TO JOIN A PUBLIC GAME WITH YOUR FRIENDSHIP GROUP.";
			text2 = GetLocalisedText("GROUP_SCREEN_ENTER_PARTY", text, "Groups Screen");
			screenText.Set(text2);
			text5 += text6;
			screenText.Append(text5);
		}
		else
		{
			text = "PRESS ENTER TO JOIN A PUBLIC GAME AND BRING EVERYONE IN THIS ROOM WITH YOU.";
			text2 = GetLocalisedText("GROUP_SCREEN_ENTER_NOPARTY", text, "Groups Screen");
			screenText.Set(text2);
			screenText.Append(text5);
		}
	}

	public static Color? GetFunctionKeyColor(GorillaKeyboardBindings binding)
	{
		if (!functionKeyColorsEnabled)
		{
			return null;
		}
		if ((uint)(binding - 10) <= 6u || (uint)(binding - 43) <= 2u)
		{
			return FunctionKeyColor;
		}
		return null;
	}

	private bool IsKeyLabelColorActive(GorillaKeyboardBindings binding)
	{
		switch (currentState)
		{
		case ComputerState.Queue:
			if (binding == GorillaKeyboardBindings.option3)
			{
				return allowedInCompetitive;
			}
			return true;
		case ComputerState.Visuals:
			return binding switch
			{
				GorillaKeyboardBindings.option3 => SubscriptionManager.IsSubscriptionFeatureAvailable(SubscriptionManager.SubscriptionFeatures.IOBT), 
				GorillaKeyboardBindings.option4 => SubscriptionManager.IsLocalSubscribed(), 
				_ => true, 
			};
		case ComputerState.Troop:
			return IsTroopOptionShown(binding);
		case ComputerState.Crossplay:
			if (binding == GorillaKeyboardBindings.option1)
			{
				return !CrossplayAlwaysOn;
			}
			return true;
		default:
			return true;
		}
	}

	private bool IsTroopOptionShown(GorillaKeyboardBindings binding)
	{
		if (limitOnlineScreens || !IsValidTroopName(troopName) || !KIDManager.HasPermissionToUseFeature(EKIDFeatures.Groups) || !KIDManager.HasPermissionToUseFeature(EKIDFeatures.Multiplayer))
		{
			return false;
		}
		return binding switch
		{
			GorillaKeyboardBindings.option1 => !troopQueueActive, 
			GorillaKeyboardBindings.option2 => troopQueueActive, 
			_ => true, 
		};
	}

	public static void RegisterOnKeyLabelColorsChanged(Action callback)
	{
		onKeyLabelColorsChanged = (Action)Delegate.Combine(onKeyLabelColorsChanged, callback);
	}

	public static void UnregisterOnKeyLabelColorsChanged(Action callback)
	{
		onKeyLabelColorsChanged = (Action)Delegate.Remove(onKeyLabelColorsChanged, callback);
	}

	public bool TryGetKeyLabelColor(GorillaKeyboardBindings binding, out Color color)
	{
		color = default;
		if (!optionTextAndKeyColorsEnabled || screenText.IsFailed)
		{
			return false;
		}
		if (!optionKeyBodyColorsEnabled)
		{
			return false;
		}
		if (pageKeyLabelColors.TryGetValue(currentState, out var value) && value.TryGetValue(binding, out color))
		{
			return IsKeyLabelColorActive(binding);
		}
		return false;
	}

	private void UpdateKeyLabelColors()
	{
		bool isFailed = screenText.IsFailed;
		ulong coloredKeys = GetColoredKeys();
		if (keyLabelColorsState != currentState || keyLabelColorsFailed != isFailed || keyLabelColorsActiveKeys != coloredKeys)
		{
			keyLabelColorsState = currentState;
			keyLabelColorsFailed = isFailed;
			keyLabelColorsActiveKeys = coloredKeys;
			onKeyLabelColorsChanged?.Invoke();
		}
	}

	private ulong GetColoredKeys()
	{
		if (!pageKeyLabelColors.TryGetValue(currentState, out var value))
		{
			return 0uL;
		}
		ulong num = 0uL;
		foreach (GorillaKeyboardBindings key in value.Keys)
		{
			if (IsKeyLabelColorActive(key))
			{
				num |= (ulong)(1L << (int)key);
			}
		}
		return num;
	}

	private static bool TryColorSentences(string text, out string colored, params Color[] colors)
	{
		if (!optionTextAndKeyColorsEnabled)
		{
			colored = text;
			return false;
		}
		if (coloredSentencesCache.TryGetValue(text, out colored))
		{
			return colored != text;
		}
		colored = text;
		coloredSentencesCache[text] = text;
		string text2 = text.Trim();
		if (text2.Length == 0)
		{
			return false;
		}
		List<string> list = SplitNonEmpty(text2.Split('\n'));
		if (list.Count != colors.Length)
		{
			list = SplitNonEmpty(sentenceEnd.Split(text2));
		}
		if (list.Count != colors.Length)
		{
			return false;
		}
		string optionWord = FindOptionWord(optionNumber.Matches(text2));
		int num = text.IndexOf(text2, StringComparison.Ordinal);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(text, 0, num);
		for (int i = 0; i < list.Count; i++)
		{
			if (i > 0)
			{
				stringBuilder.Append('\n');
			}
			AppendOptionHighlighted(stringBuilder, list[i], colors[i], optionWord);
		}
		stringBuilder.Append(text, num + text2.Length, text.Length - num - text2.Length);
		colored = stringBuilder.ToString();
		coloredSentencesCache[text] = colored;
		return true;
	}

	private static bool TryColorOptionNumbers(string text, out string colored, params (int number, Color color)[] options)
	{
		if (!optionTextAndKeyColorsEnabled)
		{
			colored = text;
			return false;
		}
		if (coloredSentencesCache.TryGetValue(text, out colored))
		{
			return colored != text;
		}
		colored = text;
		coloredSentencesCache[text] = text;
		MatchCollection matchCollection = optionNumber.Matches(text);
		string text2 = FindOptionWord(matchCollection);
		if (text2 == null)
		{
			return false;
		}
		List<(Match, Color)> list = new List<(Match, Color)>();
		foreach (Match item in matchCollection)
		{
			if (!(item.Groups[1].Value != text2))
			{
				int number = int.Parse(item.Groups[2].Value);
				int num = Array.FindIndex(options, ((int number, Color color) o) => o.number == number);
				if (num < 0)
				{
					return false;
				}
				list.Add((item, options[num].color));
			}
		}
		for (int num2 = 0; num2 < options.Length; num2++)
		{
			var (number2, _) = options[num2];
			if (list.FindAll(((Match match, Color color) f) => int.Parse(f.match.Groups[2].Value) == number2).Count != 1)
			{
				return false;
			}
		}
		StringBuilder stringBuilder = new StringBuilder();
		int num3 = 0;
		foreach (var (match2, color) in list)
		{
			stringBuilder.Append(text, num3, match2.Index - num3);
			AppendColored(stringBuilder, match2.Value, color);
			num3 = match2.Index + match2.Length;
		}
		stringBuilder.Append(text, num3, text.Length - num3);
		colored = stringBuilder.ToString();
		coloredSentencesCache[text] = colored;
		return true;
	}

	private static string FindOptionWord(MatchCollection matches)
	{
		Dictionary<string, int> dictionary = new Dictionary<string, int>();
		string text = null;
		foreach (Match match in matches)
		{
			string value = match.Groups[1].Value;
			dictionary.TryGetValue(value, out var value2);
			value2 = (dictionary[value] = value2 + 1);
			if (text == null || value2 > dictionary[text])
			{
				text = value;
			}
		}
		return text;
	}

	private static void AppendOptionHighlighted(StringBuilder builder, string line, Color color, string optionWord)
	{
		if (optionWord != null && color.a > 0f)
		{
			foreach (Match item in optionNumber.Matches(line))
			{
				if (!(item.Groups[1].Value != optionWord))
				{
					builder.Append(line, 0, item.Index);
					AppendColored(builder, item.Value, color);
					builder.Append(line, item.Index + item.Length, line.Length - item.Index - item.Length);
					return;
				}
			}
		}
		builder.Append(line);
	}

	private static string HighlightPhrase(string text, string[] phrases)
	{
		if (!optionTextAndKeyColorsEnabled || string.IsNullOrEmpty(text))
		{
			return text;
		}
		foreach (string text2 in phrases)
		{
			int num = text.IndexOf(text2, StringComparison.OrdinalIgnoreCase);
			if (num >= 0)
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append(text, 0, num);
				AppendColored(stringBuilder, text.Substring(num, text2.Length), OptionTextHighlightColor);
				stringBuilder.Append(text, num + text2.Length, text.Length - num - text2.Length);
				return stringBuilder.ToString();
			}
		}
		return text;
	}

	private static string HighlightNumberKeys(string text)
	{
		return HighlightPhrase(text, numberKeysPhrases);
	}

	public static string HighlightEnterKey(string text)
	{
		return HighlightPhrase(text, enterKeyPhrases);
	}

	private static string HighlightVolumeRange(string text)
	{
		return HighlightPhrase(text, volumeRangePhrases);
	}

	private static string HighlightNumberedEntries(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		return numberedEntry.Replace(text, (Match match) => HighlightNumber(match.Groups[1].Value));
	}

	private static string HighlightNumber(string number)
	{
		if (!optionTextAndKeyColorsEnabled)
		{
			return number + ")";
		}
		StringBuilder stringBuilder = new StringBuilder();
		AppendColored(stringBuilder, number + ")", OptionTextHighlightColor);
		return stringBuilder.ToString();
	}

	private static void AppendColored(StringBuilder builder, string text, Color color)
	{
		if (color.a <= 0f)
		{
			builder.Append(text);
		}
		else
		{
			builder.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(OptionTextHighlightColor)).Append('>')
				.Append(text)
				.Append("</color>");
		}
	}

	private static List<string> SplitNonEmpty(string[] pieces)
	{
		List<string> list = new List<string>();
		for (int i = 0; i < pieces.Length; i++)
		{
			string text = pieces[i].Trim();
			if (text.Length > 0)
			{
				list.Add(text);
			}
		}
		return list;
	}

	private void ProcessMessagesKey()
	{
		if (currentState == ComputerState.Messages && mailCheckoutState == MailCheckoutState.InProgress)
		{
			return;
		}
		if (currentState != ComputerState.Messages)
		{
			if (mailCheckoutState != MailCheckoutState.InProgress && (mailCheckoutState != MailCheckoutState.Done || mailCheckoutResultSeen))
			{
				mailCheckoutState = MailCheckoutState.None;
				mailIndex = 0;
			}
			SwitchState(ComputerState.Messages);
		}
		else
		{
			mailCheckoutState = MailCheckoutState.None;
			if (BananaMail.Status != BananaMail.BananaMailStatus.ready || mailIndex >= BananaMail.Messages.Length)
			{
				SwitchState(ComputerState.Startup);
				UpdateScreen();
				return;
			}
			mailIndex++;
		}
		mailPage = 0;
		UpdateScreen();
	}

	private void ProcessMessagesState(GorillaKeyboardBindings buttonPressed)
	{
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			TryStartMailCheckout();
			break;
		case GorillaKeyboardBindings.up:
			if (mailPage > 0)
			{
				mailPage--;
			}
			break;
		case GorillaKeyboardBindings.down:
			if (mailPage < mailPageCount - 1)
			{
				mailPage++;
			}
			break;
		case GorillaKeyboardBindings.delete:
			ProcessStartupState(buttonPressed);
			break;
		case GorillaKeyboardBindings.enter:
			break;
		}
	}

	private void TryStartMailCheckout()
	{
		if (mailCheckoutState == MailCheckoutState.None)
		{
			if (BananaMail.Status != BananaMail.BananaMailStatus.ready || mailIndex >= BananaMail.Messages.Length || !BananaMail.Messages[mailIndex].OffersFanClubSignUp || ShowMailCheckoutBlocked())
			{
				return;
			}
			if (ShowsMailSteamWarning)
			{
				mailCheckoutState = MailCheckoutState.SteamWarning;
				mailPage = 0;
				return;
			}
		}
		else if (mailCheckoutState != MailCheckoutState.SteamWarning)
		{
			return;
		}
		if (!ShowMailCheckoutBlocked())
		{
			mailCheckoutState = MailCheckoutState.InProgress;
			mailCheckoutResultSeen = false;
			if (!FanClubCheckout.Start(SubscriptionManager.SubscriptionTerm.MONTHLY, OnMailCheckoutComplete))
			{
				mailCheckoutState = (FanClubCheckout.InProgress ? MailCheckoutState.Busy : MailCheckoutState.Unavailable);
			}
		}
	}

	private bool ShowMailCheckoutBlocked()
	{
		if (SubscriptionManager.IsLocalSubscribed())
		{
			mailCheckoutState = MailCheckoutState.AlreadySubscribed;
		}
		else if (FanClubCheckout.InProgress)
		{
			mailCheckoutState = MailCheckoutState.Busy;
		}
		else
		{
			if (FanClubCheckout.CanStart)
			{
				return false;
			}
			mailCheckoutState = MailCheckoutState.Unavailable;
		}
		mailPage = 0;
		return true;
	}

	private void OnMailCheckoutComplete(FanClubCheckout.Result result)
	{
		if (mailCheckoutState == MailCheckoutState.InProgress)
		{
			mailCheckoutState = MailCheckoutState.Done;
			mailCheckoutResult = result;
			mailCheckoutResultSeen = false;
			if (currentState == ComputerState.Messages)
			{
				UpdateScreen();
			}
		}
	}

	private void OnBananaMailStatusChange()
	{
		if (currentState == ComputerState.Messages)
		{
			UpdateScreen();
		}
	}

	private void MessagesScreen()
	{
		string localisedText = GetLocalisedText("MAIL_EXIT_HINT", "DELETE: EXIT", "Messages Screen");
		mailContentLines.Clear();
		if (BananaMail.Status != BananaMail.BananaMailStatus.ready)
		{
			mailContentLines.Add(GetLocalisedText("MAIL_UNAVAILABLE_TITLE", "NO BANANA", "Messages Screen"));
			mailContentLines.Add(string.Empty);
			WrapMailText(GetLocalisedText("MAIL_UNAVAILABLE", "TRY AGAIN LATER.", "Messages Screen"), mailContentLines);
			DrawMailScreen("BANAN@MAIL =", localisedText, localisedText);
			return;
		}
		BananaMail.BananaMailMessage[] messages = BananaMail.Messages;
		string localisedText2 = GetLocalisedText("MAIL_NEXT_HINT", "PRESS BANANA FOR THE NEXT MESSAGE", "Messages Screen");
		if (mailCheckoutState != MailCheckoutState.None)
		{
			MailCheckoutScreen(localisedText2, localisedText);
			return;
		}
		if (mailIndex >= messages.Length)
		{
			mailContentLines.Add(GetLocalisedText("MAIL_END", "HAVE A BANANA!", "Messages Screen"));
			mailContentLines.Add(string.Empty);
			mailContentLines.AddRange(MailEndBanana);
			string text = GetLocalisedText("MAIL_UNAVAILABLE_TITLE", "NO BANANA", "Messages Screen") + "\n" + localisedText;
			DrawMailScreen("BANAN@MAIL =", text, text, highlightFirstHintLine: false);
			return;
		}
		BananaMail.BananaMailMessage bananaMailMessage = messages[mailIndex];
		BananaMail.MarkMessageRead(bananaMailMessage.GetId());
		string text2 = ((bananaMailMessage.SubjectKey != null) ? GetLocalisedText(bananaMailMessage.SubjectKey, bananaMailMessage.Subject, "Messages Screen") : bananaMailMessage.Subject);
		string body = ((bananaMailMessage.BodyKey != null) ? GetLocalisedText(bananaMailMessage.BodyKey, bananaMailMessage.Body, "Messages Screen") : bananaMailMessage.Body);
		WrapMailText(GetLocalisedText("MAIL_SENT", "SENT:", "Messages Screen") + " " + bananaMailMessage.Sent.ToString("M/d/yyyy", CultureInfo.InvariantCulture), mailContentLines);
		WrapMailText(GetLocalisedText("MAIL_SUBJECT", "SUBJ:", "Messages Screen") + " " + text2, mailContentLines);
		mailContentLines.Add(string.Empty);
		AddMailBody(body, bananaMailMessage.HighlightPhrases);
		string header = "BANAN@MAIL = " + GetLocalisedText("MAIL_MESSAGE_NUMBER", "MSG", "Messages Screen") + $" {mailIndex + 1}/{messages.Length}";
		string localisedText3 = GetLocalisedText("MAIL_PAGE_HINT", "UP/DOWN: PAGE", "Messages Screen");
		DrawMailScreen(header, localisedText2 + "\n" + localisedText3 + "  " + localisedText, localisedText2 + "\n" + localisedText);
	}

	private void MailCheckoutScreen(string nextHint, string exitHint)
	{
		string text = nextHint + "\n" + exitHint;
		if (mailCheckoutState == MailCheckoutState.SteamWarning)
		{
			mailContentLines.Add(GetLocalisedText("MAIL_STEAM_WARNING_TITLE", "STEAM-SPECIFIC DETAILS:", "Messages Screen"));
			mailContentLines.Add(string.Empty);
			WrapMailText(GetLocalisedText("MAIL_STEAM_WARNING", "-YOU NEED A CREDIT OR DEBIT CARD ON YOUR ACCOUNT (EVEN IF YOU USE STEAM WALLET).\n-UPDATE STEAMVR, NO MODS, & STEAM OVERLAY IS TURNED ON.\n-PLEASE USE PCVR STEAMVR (HORIZON LINK OR WIRED) TO BUY. NOT STEAMLINK ON META STORE!\n-NOT WORKING? CONTACT STEAM FOR PAYMENT SUPPORT.", "Messages Screen"), mailContentLines);
			string localisedText = GetLocalisedText("MAIL_CONTINUE_HINT", "OPTION 1: CONTINUE", "Messages Screen");
			string localisedText2 = GetLocalisedText("MAIL_PAGE_HINT", "UP/DOWN: PAGE", "Messages Screen");
			DrawMailScreen("BANAN@MAIL =", nextHint + "\n" + localisedText + "  " + localisedText2 + "  " + exitHint, nextHint + "\n" + localisedText + "  " + exitHint);
			return;
		}
		string text2;
		if (mailCheckoutState != MailCheckoutState.InProgress)
		{
			if (mailCheckoutState == MailCheckoutState.AlreadySubscribed)
			{
				text2 = GetLocalisedText("MAIL_CHECKOUT_ALREADY_SUBSCRIBED", "YOU'RE ALREADY IN THE FAN CLUB! THANKS FOR BEING A VERY IMPORTANT MONKE (V.I.M.)!", "Messages Screen");
			}
			else if (mailCheckoutState == MailCheckoutState.Busy)
			{
				text2 = GetLocalisedText("MAIL_CHECKOUT_BUSY", "ANOTHER PURCHASE IS ALREADY IN PROGRESS. FINISH IT, THEN TRY AGAIN.", "Messages Screen");
			}
			else if (mailCheckoutState == MailCheckoutState.Unavailable)
			{
				text2 = GetLocalisedText("MAIL_CHECKOUT_UNAVAILABLE", "THE FAN CLUB ISN'T AVAILABLE ON THIS PLATFORM. SORRY!", "Messages Screen");
			}
			else if (mailCheckoutResult != FanClubCheckout.Result.Success)
			{
				text2 = ((mailCheckoutResult != FanClubCheckout.Result.Cancel) ? GetLocalisedText("MAIL_CHECKOUT_FAIL", "PURCHASE FAILED! WE'RE NOT SURE WHAT HAPPENED, BUT PLEASE CHECK YOUR INFORMATION, OR TRY AGAIN LATER. IF IT LOOKED LIKE THE PURCHASE SHOULD HAVE SUCCEEDED, TRY RESTARTING THE GAME.", "Messages Screen") : GetLocalisedText("MAIL_CHECKOUT_CANCEL", "PURCHASE CANCELED! WE'LL BE HERE IF YOU CHANGE YOUR MIND!", "Messages Screen"));
			}
			else
			{
				text2 = GetLocalisedText("MAIL_CHECKOUT_SUCCESS", "SUBSCRIPTION SUCCESSFUL! WELCOME TO THE FAN CLUB, YOU ARE NOW A VERY IMPORTANT MONKE (V.I.M.)!", "Messages Screen");
			}
		}
		else
		{
			text2 = GetLocalisedText("MAIL_CHECKOUT_IN_PROGRESS", "OPENING THE CHECKOUT...", "Messages Screen");
			text = exitHint;
		}
		if (mailCheckoutState == MailCheckoutState.Done)
		{
			mailCheckoutResultSeen = true;
		}
		WrapMailText(text2, mailContentLines);
		DrawMailScreen("BANAN@MAIL =", text, text);
	}

	private void DrawMailScreen(string header, string hintWithPages, string hintOnePage, bool highlightFirstHintLine = true)
	{
		int mailContentRows = GetMailContentRows(hintWithPages);
		mailPageCount = Mathf.Max(1, (mailContentLines.Count + mailContentRows - 1) / mailContentRows);
		if (mailPageCount == 1)
		{
			mailContentRows = GetMailContentRows(hintOnePage);
		}
		mailPage = Mathf.Clamp(mailPage, 0, mailPageCount - 1);
		string text = header;
		if (mailPageCount > 1)
		{
			string text2 = GetLocalisedText("MAIL_PAGE_NUMBER", "PAGE", "Messages Screen") + $" {mailPage + 1}/{mailPageCount}";
			text = text + new string(' ', Mathf.Max(1, 44 - header.Length - text2.Length)) + text2;
		}
		mailScreen.Clear();
		AppendColored(mailScreen, text, OptionTextHighlightColor);
		int num = mailPage * mailContentRows;
		for (int i = 0; i < mailContentRows; i++)
		{
			mailScreen.Append('\n');
			int num2 = num + i;
			if (num2 < mailContentLines.Count)
			{
				mailScreen.Append(mailContentLines[num2]);
			}
		}
		mailScreen.Append('\n');
		for (int j = 0; j < mailHintLines.Count; j++)
		{
			mailScreen.Append('\n');
			mailScreen.Append((j == 0 && !highlightFirstHintLine) ? mailHintLines[j] : HighlightMailHintKeys(mailHintLines[j]));
		}
		screenText.Set(mailScreen.ToString());
	}

	private void AddMailBody(string body, string[] highlightPhrases)
	{
		if (highlightPhrases == null || highlightPhrases.Length == 0)
		{
			WrapMailText(body, mailContentLines);
			return;
		}
		string[] array = highlightPhrases;
		foreach (string text in array)
		{
			if (!string.IsNullOrEmpty(text))
			{
				body = body.Replace(text, text.ToUpperInvariant().Replace(' ', '\u001f'), StringComparison.OrdinalIgnoreCase);
			}
		}
		int count = mailContentLines.Count;
		WrapMailText(body, mailContentLines);
		for (int j = count; j < mailContentLines.Count; j++)
		{
			string text2 = mailContentLines[j].Replace('\u001f', ' ');
			array = highlightPhrases;
			foreach (string text3 in array)
			{
				mailSinglePhrase[0] = text3;
				text2 = HighlightPhrase(text2, mailSinglePhrase);
			}
			mailContentLines[j] = text2;
		}
	}

	private static string HighlightMailHintKeys(string hintLine)
	{
		string[][] array = mailHintKeyPhrases;
		foreach (string[] phrases in array)
		{
			hintLine = HighlightPhrase(hintLine, phrases);
		}
		return hintLine;
	}

	private int GetMailContentRows(string hint)
	{
		mailHintLines.Clear();
		WrapMailText(hint, mailHintLines);
		return Mathf.Max(1, 13 - mailHintLines.Count);
	}

	private static void WrapMailText(string text, List<string> lines)
	{
		StringBuilder stringBuilder = new StringBuilder(44);
		string[] array = text.Replace("\r", string.Empty).Split('\n');
		foreach (string text2 in array)
		{
			int j;
			for (j = 0; j < text2.Length && text2[j] == ' '; j++)
			{
			}
			stringBuilder.Clear();
			stringBuilder.Append(' ', Mathf.Min(j, 22));
			bool flag = false;
			string[] array2 = text2.Substring(j).Split(' ');
			foreach (string text3 in array2)
			{
				if (text3.Length == 0)
				{
					if (flag && stringBuilder.Length < 44)
					{
						stringBuilder.Append(' ');
					}
					continue;
				}
				string text4 = text3;
				while (text4.Length > 0)
				{
					int num = (flag ? 1 : 0);
					if (stringBuilder.Length + num + text4.Length <= 44)
					{
						if (flag)
						{
							stringBuilder.Append(' ');
						}
						stringBuilder.Append(text4);
						flag = true;
						text4 = string.Empty;
					}
					else if (flag)
					{
						lines.Add(stringBuilder.ToString());
						stringBuilder.Clear();
						flag = false;
					}
					else
					{
						int num2 = Mathf.Max(1, 44 - stringBuilder.Length);
						stringBuilder.Append(text4, 0, num2);
						text4 = text4.Substring(num2);
						lines.Add(stringBuilder.ToString());
						stringBuilder.Clear();
					}
				}
			}
			lines.Add(stringBuilder.ToString());
		}
	}

	private void InitializeMicState()
	{
		pttType = PlayerPrefs.GetString("pttType", "OPEN MIC");
		if (pttType == "ALL CHAT")
		{
			pttType = "OPEN MIC";
			PlayerPrefs.SetString("pttType", pttType);
			PlayerPrefs.Save();
		}
	}

	private void ProcessMicState(GorillaKeyboardBindings buttonPressed)
	{
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			pttType = "OPEN MIC";
			PlayerPrefs.SetString("pttType", pttType);
			PlayerPrefs.Save();
			break;
		case GorillaKeyboardBindings.option2:
			pttType = "PUSH TO TALK";
			PlayerPrefs.SetString("pttType", pttType);
			PlayerPrefs.Save();
			break;
		case GorillaKeyboardBindings.option3:
			pttType = "PUSH TO MUTE";
			PlayerPrefs.SetString("pttType", pttType);
			PlayerPrefs.Save();
			break;
		}
	}

	private void RefreshMicAvailability()
	{
		if (!(Time.realtimeSinceStartup < lastMicAvailabilityCheckTime + 1f))
		{
			lastMicAvailabilityCheckTime = Time.realtimeSinceStartup;
			micDeviceFound = micPermissionGranted && Microphone.devices.Length != 0;
		}
	}

	private static string GetMicInputTestUnavailableReason()
	{
		if (NetworkSystem.Instance == null || !NetworkSystem.Instance.InRoom)
		{
			return "NOT AVAILABLE. JOIN A ROOM TO TEST YOUR MIC.";
		}
		if (!(NetworkSystem.Instance.LocalRecorder is GTRecorder { IsRecording: not false }))
		{
			return "NOT AVAILABLE. MIC IS NOT RECORDING.";
		}
		return null;
	}

	private void MicScreen()
	{
		if (KIDManager.GetPermissionDataByFeature(EKIDFeatures.Voice_Chat).ManagedBy == Permission.ManagedByEnum.PROHIBITED)
		{
			MicScreen_KIdProhibited();
			return;
		}
		RefreshMicAvailability();
		bool flag = false;
		string text = "";
		if (!micDeviceFound)
		{
			flag = true;
			text = "NO MICROPHONE DETECTED";
		}
		if (flag)
		{
			string localisedText = GetLocalisedText("MIC_SCREEN_MIC_DISABLED", "MIC DISABLED: ", "Mic Screen");
			screenText.Set(localisedText.TrailingSpace() + text);
			return;
		}
		string fallback = "PRESS OPTION 1 = ALL CHAT.\nPRESS OPTION 2 = PUSH TO TALK.\nPRESS OPTION 3 = PUSH TO MUTE.";
		string localisedText2 = GetLocalisedText("MIC_SCREEN_OPTIONS", fallback, "Mic Screen");
		TryColorSentences(localisedText2, out var colored, MicAllChatColor, MicPushToTalkColor, MicPushToMuteColor);
		screenText.Set(colored);
		fallback = "\n\nCURRENT MIC SETTING:";
		localisedText2 = GetLocalisedText("MIC_SCREEN_CURRENT", fallback, "Mic Screen");
		screenText.Append(localisedText2.TrailingSpace());
		string key = "";
		switch (pttType)
		{
		case "PUSH TO MUTE":
			key = "PUSH_TO_MUTE_MIC";
			break;
		case "PUSH TO TALK":
			key = "PUSH_TO_TALK_MIC";
			break;
		case "OPEN MIC":
			key = "OPEN_MIC";
			break;
		case "ALL CHAT":
			key = "OPEN_MIC";
			break;
		}
		localisedText2 = GetLocalisedText(key, pttType, "Mic Screen");
		screenText.Append(localisedText2);
		if (pttType == "PUSH TO MUTE")
		{
			fallback = "- MIC IS OPEN.\n- HOLD ANY FACE BUTTON TO MUTE.";
			localisedText2 = GetLocalisedText("MIC_SCREEN_PUSH_TO_MUTE_TOOLTIP", fallback, "Mic Screen");
			screenText.Append("\n" + localisedText2.Trim() + "\n\n");
		}
		else if (pttType == "PUSH TO TALK")
		{
			fallback = "- MIC IS MUTED.\n- HOLD ANY FACE BUTTON TO TALK.";
			localisedText2 = GetLocalisedText("MIC_SCREEN_PUSH_TO_TALK_TOOLTIP", fallback, "Mic Screen");
			screenText.Append("\n" + localisedText2.Trim() + "\n\n");
		}
		else
		{
			screenText.Append("\n\n\n");
		}
		string micInputTestUnavailableReason = GetMicInputTestUnavailableReason();
		if (micInputTestUnavailableReason != null)
		{
			micInputTestTimer = 0f;
			lastMicInputTestTime = Time.realtimeSinceStartup;
			fallback = "INPUT TEST: ";
			localisedText2 = GetLocalisedText("MIC_SCREEN_INPUT_TEST_LABEL", fallback, "Mic Screen");
			screenText.Append(localisedText2.TrimStart('\n'));
			screenText.Append(micInputTestUnavailableReason);
			return;
		}
		if (speakerLoudness == null)
		{
			speakerLoudness = GorillaTagger.Instance.offlineVRRig.GetComponent<GorillaSpeakerLoudness>();
		}
		if (!(speakerLoudness != null))
		{
			return;
		}
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		float num = Mathf.Min(realtimeSinceStartup - lastMicInputTestTime, 1f);
		lastMicInputTestTime = realtimeSinceStartup;
		float num2 = Mathf.Sqrt(speakerLoudness.LoudnessNormalized);
		if (num2 <= 0.01f)
		{
			micInputTestTimer += num;
		}
		else
		{
			micInputTestTimer = 0f;
		}
		if (pttType != "OPEN MIC")
		{
			bool flag2 = false;
			bool flag3 = false;
			bool flag4 = false;
			bool flag5 = ControllerInputPoller.PrimaryButtonPress(XRNode.RightHand);
			flag2 = ControllerInputPoller.SecondaryButtonPress(XRNode.RightHand);
			flag3 = ControllerInputPoller.PrimaryButtonPress(XRNode.LeftHand);
			flag4 = ControllerInputPoller.SecondaryButtonPress(XRNode.LeftHand);
			bool flag6 = flag5 | flag2 | flag3 | flag4;
			if (flag6 && pttType == "PUSH TO MUTE")
			{
				fallback = "INPUT TEST: ";
				localisedText2 = GetLocalisedText("MIC_SCREEN_INPUT_TEST_LABEL", fallback, "Mic Screen");
				screenText.Append(localisedText2.TrimStart('\n'));
				return;
			}
			if (!flag6 && pttType == "PUSH TO TALK")
			{
				fallback = "INPUT TEST: ";
				localisedText2 = GetLocalisedText("MIC_SCREEN_INPUT_TEST_LABEL", fallback, "Mic Screen");
				screenText.Append(localisedText2.TrimStart('\n'));
				return;
			}
		}
		if (micInputTestTimer >= micInputTestTimerThreshold)
		{
			fallback = "NO MIC INPUT DETECTED. CHECK MIC SETTINGS IN THE OPERATING SYSTEM.";
			localisedText2 = GetLocalisedText("MIC_SCREEN_INPUT_TEST_NO_MIC", fallback, "Mic Screen");
			screenText.Append(localisedText2);
			return;
		}
		fallback = "INPUT TEST: ";
		localisedText2 = GetLocalisedText("MIC_SCREEN_INPUT_TEST_LABEL", fallback, "Mic Screen");
		screenText.Append(localisedText2.TrimStart('\n'));
		for (int i = 0; i < Mathf.FloorToInt(num2 * 50f); i++)
		{
			screenText.Append("|");
		}
	}

	private void InitializeNameState()
	{
		int num = PlayerPrefs.GetInt("nameTagsOn", -1);
		Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Custom_Nametags);
		switch (permissionDataByFeature.ManagedBy)
		{
		case Permission.ManagedByEnum.PLAYER:
			if (num == -1)
			{
				NametagsEnabled = permissionDataByFeature.Enabled;
			}
			else
			{
				NametagsEnabled = num > 0;
			}
			break;
		case Permission.ManagedByEnum.GUARDIAN:
			NametagsEnabled = permissionDataByFeature.Enabled && num > 0;
			break;
		case Permission.ManagedByEnum.PROHIBITED:
			NametagsEnabled = false;
			break;
		}
		savedName = PlayerPrefs.GetString("playerName", "gorilla");
		NetworkSystem.Instance.SetMyNickName(savedName);
		currentName = savedName;
		VRRigCache.Instance.localRig.Rig.UpdateName();
		exactOneWeek = exactOneWeekFile.text.Split('\n');
		anywhereOneWeek = anywhereOneWeekFile.text.Split('\n');
		anywhereTwoWeek = anywhereTwoWeekFile.text.Split('\n');
		for (int i = 0; i < exactOneWeek.Length; i++)
		{
			exactOneWeek[i] = exactOneWeek[i].ToLower().TrimEnd('\r', '\n');
		}
		for (int j = 0; j < anywhereOneWeek.Length; j++)
		{
			anywhereOneWeek[j] = anywhereOneWeek[j].ToLower().TrimEnd('\r', '\n');
		}
		for (int k = 0; k < anywhereTwoWeek.Length; k++)
		{
			anywhereTwoWeek[k] = anywhereTwoWeek[k].ToLower().TrimEnd('\r', '\n');
		}
	}

	private void SwitchToWarningState()
	{
		warningConfirmationInputString = string.Empty;
		SwitchState(ComputerState.NameWarning, clearStack: false);
	}

	public void ProcessNameState(GorillaKeyboardBindings buttonPressed)
	{
		if (!KIDManager.HasPermissionToUseFeature(EKIDFeatures.Custom_Nametags))
		{
			return;
		}
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.enter:
			if (currentName != savedName && currentName != "" && NametagsEnabled)
			{
				CheckAutoBanListForPlayerName(currentName);
			}
			break;
		case GorillaKeyboardBindings.delete:
			if (currentName.Length > 0 && NametagsEnabled)
			{
				currentName = currentName.Substring(0, currentName.Length - 1);
			}
			break;
		case GorillaKeyboardBindings.option1:
			UpdateNametagSetting(!NametagsEnabled);
			break;
		default:
		{
			if (NametagsEnabled && currentName.Length < 12 && buttonPressed.TryGetTypedText(out var text))
			{
				currentName += text;
			}
			break;
		}
		}
	}

	private void ProcessNameWarningState(GorillaKeyboardBindings buttonPressed)
	{
		string text;
		if (warningConfirmationInputString.ToLower() == "yes")
		{
			PopState();
		}
		else if (buttonPressed == GorillaKeyboardBindings.delete)
		{
			if (warningConfirmationInputString.Length > 0)
			{
				warningConfirmationInputString = warningConfirmationInputString.Substring(0, warningConfirmationInputString.Length - 1);
			}
		}
		else if (warningConfirmationInputString.Length < 3 && buttonPressed.TryGetTypedText(out text))
		{
			warningConfirmationInputString += text;
		}
	}

	private void NameWarningScreen()
	{
		string fallback = "<color=red>WARNING: PLEASE CHOOSE A BETTER NAME\n\nENTERING ANOTHER BAD NAME WILL RESULT IN A BAN</color>";
		string localisedText = GetLocalisedText("WARNING_SCREEN", fallback, "Name Warning Screen");
		screenText.Set(localisedText);
		if (warningConfirmationInputString.ToLower() == "yes")
		{
			fallback = "\n\nPRESS ANY KEY TO CONTINUE";
			localisedText = GetLocalisedText("WARNING_SCREEN_CONFIRMATION", fallback, "Name Warning Screen");
			screenText.Append(localisedText);
		}
		else
		{
			fallback = "\n\nTYPE 'YES' TO CONFIRM:";
			localisedText = GetLocalisedText("WARNING_SCREEN_TYPE_YES", fallback, "Name Warning Screen");
			screenText.Append(localisedText.TrailingSpace());
			screenText.Append(warningConfirmationInputString);
		}
	}

	private void NameScreen()
	{
		Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Custom_Nametags);
		if (KIDManager.HasPermissionToUseFeature(EKIDFeatures.Custom_Nametags))
		{
			string fallback = "PRESS ENTER TO CHANGE YOUR NAME TO THE ENTERED NEW NAME.\n\n";
			string localisedText = GetLocalisedText("NAME_SCREEN", fallback, "Name Screen");
			screenText.Set(localisedText);
			fallback = "CURRENT NAME: ";
			localisedText = GetLocalisedText("CURRENT_NAME", fallback, "Name Screen");
			screenText.Append(localisedText.TrailingSpace());
			screenText.Append(savedName);
			if (NametagsEnabled)
			{
				fallback = "NEW NAME: ";
				localisedText = GetLocalisedText("NEW_NAME", fallback, "Name Screen");
				screenText.Append(localisedText.TrailingSpace());
				screenText.Append(currentName);
				if (nameCheckRateLimited)
				{
					NameCheckRateLimitedMessage();
				}
			}
			fallback = "PRESS OPTION 1 TO TOGGLE NAMETAGS.\nCURRENTLY NAMETAGS ARE: ";
			localisedText = GetLocalisedText("NAME_SCREEN_TOGGLE_NAMETAGS", fallback, "Name Screen");
			string key = (NametagsEnabled ? "ON_KEY" : "OFF_KEY");
			TryColorOptionNumbers(localisedText, out var colored, (1, NameNametagsColor));
			screenText.Append(colored.TrailingSpace());
			fallback = (NametagsEnabled ? "ON" : "OFF");
			localisedText = GetLocalisedText(key, fallback, "Name Screen");
			screenText.Append(localisedText);
		}
		else if (permissionDataByFeature.ManagedBy == Permission.ManagedByEnum.PROHIBITED)
		{
			NameScreen_KIdProhibited();
		}
		else
		{
			NameScreen_Permission();
		}
	}

	private void InitializeQueueState()
	{
		currentQueue = PlayerPrefs.GetString("currentQueue", "DEFAULT");
		allowedInCompetitive = PlayerPrefs.GetInt("allowedInCompetitive", 0) == 1;
		if (!allowedInCompetitive && currentQueue == "COMPETITIVE")
		{
			PlayerPrefs.SetString("currentQueue", "DEFAULT");
			PlayerPrefs.Save();
			currentQueue = "DEFAULT";
		}
	}

	private void ProcessQueueState(GorillaKeyboardBindings buttonPressed)
	{
		if (limitOnlineScreens)
		{
			return;
		}
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			JoinQueue("DEFAULT");
			break;
		case GorillaKeyboardBindings.option2:
			JoinQueue("MINIGAMES");
			break;
		case GorillaKeyboardBindings.option3:
			if (allowedInCompetitive)
			{
				JoinQueue("COMPETITIVE");
			}
			break;
		}
	}

	private void JoinQueue(string queueName, bool isTroopQueue = false)
	{
		currentQueue = queueName;
		troopQueueActive = isTroopQueue;
		currentTroopPopulation = -1;
		PlayerPrefs.SetString("currentQueue", currentQueue);
		PlayerPrefs.SetInt("troopQueueActive", troopQueueActive ? 1 : 0);
		PlayerPrefs.Save();
	}

	private void QueueScreen()
	{
		if (limitOnlineScreens)
		{
			LimitedOnlineFunctionalityScreen();
			return;
		}
		string fallback = "THIS OPTION AFFECTS WHO YOU PLAY WITH. DEFAULT IS FOR ANYONE TO PLAY NORMALLY. MINIGAMES IS FOR PEOPLE LOOKING TO PLAY WITH THEIR OWN MADE UP RULES.";
		string localisedText = GetLocalisedText("QUEUE_SCREEN", fallback, "Queue Screen");
		screenText.Set(localisedText.TrailingSpace());
		if (allowedInCompetitive)
		{
			fallback = "COMPETITIVE IS FOR PLAYERS WHO WANT TO PLAY THE GAME AND TRY AS HARD AS THEY CAN.";
			localisedText = GetLocalisedText("COMPETITIVE_DESC", fallback, "Queue Screen");
			screenText.Append(localisedText.TrailingSpace());
			fallback = "PRESS OPTION 1 FOR DEFAULT, OPTION 2 FOR MINIGAMES, OR OPTION 3 FOR COMPETITIVE.";
			localisedText = GetLocalisedText("QUEUE_SCREEN_ALL_QUEUES", fallback, "Queue Screen");
			TryColorOptionNumbers(localisedText, out var colored, (1, QueueDefaultColor), (2, QueueMinigamesColor), (3, QueueCompetitiveColor));
			screenText.Append(colored);
		}
		else
		{
			fallback = "BEAT THE OBSTACLE COURSE IN CITY TO ALLOW COMPETITIVE PLAY.";
			localisedText = GetLocalisedText("BEAT_OBSTACLE_COURSE", fallback, "Queue Screen");
			screenText.Append(localisedText.TrailingSpace());
			fallback = "PRESS OPTION 1 FOR DEFAULT, OR OPTION 2 FOR MINIGAMES.";
			localisedText = GetLocalisedText("QUEUE_SCREEN_DEFAULT_QUEUES", fallback, "Queue Screen");
			TryColorOptionNumbers(localisedText, out var colored2, (1, QueueDefaultColor), (2, QueueMinigamesColor));
			screenText.Append(colored2);
		}
		fallback = "\n\nCURRENT QUEUE:";
		localisedText = GetLocalisedText("CURRENT_QUEUE", fallback, "Queue Screen");
		screenText.Append(localisedText.TrailingSpace());
		string text = "DEFAULT_QUEUE";
		text = currentQueue switch
		{
			"COMPETITIVE" => "COMPETITIVE_QUEUE", 
			"MINIGAMES" => "MINIGAMES_QUEUE", 
			_ => "DEFAULT_QUEUE", 
		};
		fallback = currentQueue;
		localisedText = GetLocalisedText(text, fallback, "Queue Screen");
		screenText.Append(localisedText);
	}

	private void InitializeRedeemState()
	{
		RedemptionStatus = RedemptionResult.Empty;
	}

	private void ProcessRedemptionState(GorillaKeyboardBindings buttonPressed)
	{
		if (RedemptionStatus == RedemptionResult.Checking)
		{
			return;
		}
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.enter:
			if (redemptionCode != "")
			{
				if (redemptionCode.Length < 8)
				{
					RedemptionStatus = RedemptionResult.Invalid;
					break;
				}
				CodeRedemption.Instance.HandleCodeRedemption(redemptionCode);
				RedemptionStatus = RedemptionResult.Checking;
			}
			else if (RedemptionStatus != RedemptionResult.Success)
			{
				RedemptionStatus = RedemptionResult.Empty;
			}
			break;
		case GorillaKeyboardBindings.delete:
			if (redemptionCode.Length > 0)
			{
				redemptionCode = redemptionCode.Substring(0, redemptionCode.Length - 1);
			}
			break;
		default:
		{
			if (redemptionCode.Length < 8 && buttonPressed.TryGetTypedText(out var text))
			{
				redemptionCode += text;
			}
			break;
		}
		}
	}

	private void RedemptionScreen()
	{
		string fallback = "TYPE REDEMPTION CODE AND PRESS ENTER";
		string localisedText = GetLocalisedText("REDEMPTION_INTRO", fallback, "Redemption Screen");
		screenText.Set(localisedText);
		fallback = "\n\nCODE: " + redemptionCode;
		localisedText = GetLocalisedText("REDEMPTION_CODE_LABEL", fallback, "Redemption Screen");
		screenText.Append(localisedText.TrailingSpace());
		screenText.Append(redemptionCode);
		switch (RedemptionStatus)
		{
		case RedemptionResult.Invalid:
			fallback = "\n\nINVALID CODE";
			localisedText = GetLocalisedText("REDEMPTION_CODE_INVALID", fallback, "Redemption Screen");
			screenText.Append(localisedText);
			break;
		case RedemptionResult.Checking:
			fallback = "\n\nVALIDATING...";
			localisedText = GetLocalisedText("REDEMPTION_CODE_VALIDATING", fallback, "Redemption Screen");
			screenText.Append(localisedText);
			break;
		case RedemptionResult.AlreadyUsed:
			fallback = "\n\nCODE ALREADY CLAIMED";
			localisedText = GetLocalisedText("REDEMPTION_CODE_ALREADY_USED", fallback, "Redemption Screen");
			screenText.Append(localisedText);
			break;
		case RedemptionResult.TooEarly:
			fallback = "CODE IS NOT REDEEMABLE UNTIL";
			localisedText = GetLocalisedText("REDEMPTION_CODE_TOO_EARLY", fallback, "Redemption Screen");
			screenText.Append(RedemptionRestrictionTime.HasValue ? ("\n\n" + localisedText + "\n" + RedemptionRestrictionTime.Value.ToLocalTime().ToString("f").ToUpper()) : ("\n\n" + localisedText + "\n[MISSING]"));
			break;
		case RedemptionResult.TooLate:
			fallback = "CODE EXPIRED";
			localisedText = GetLocalisedText("REDEMPTION_CODE_TOO_LATE", fallback, "Redemption Screen");
			screenText.Append(RedemptionRestrictionTime.HasValue ? ("\n\n" + localisedText + "\n" + RedemptionRestrictionTime.Value.ToLocalTime().ToString("f").ToUpper()) : ("\n\n" + localisedText + "\n[MISSING]"));
			break;
		case RedemptionResult.AlreadyGranted:
			fallback = "ITEM ALREADY GRANTED";
			localisedText = GetLocalisedText("REDEMPTION_CODE_ALREADY_GRANTED", fallback, "Redemption Screen");
			screenText.Append("\n\n" + localisedText);
			break;
		case RedemptionResult.Success:
			fallback = "\n\nSUCCESSFULLY CLAIMED!";
			localisedText = GetLocalisedText("REDEMPTION_CODE_SUCCESS", fallback, "Redemption Screen");
			screenText.Append(localisedText);
			break;
		case RedemptionResult.Empty:
			break;
		}
	}

	private void InitializeRoomState()
	{
	}

	private void ProcessRoomState(GorillaKeyboardBindings buttonPressed)
	{
		if (TryEnterGamesSecretCode(buttonPressed) || IsRoomLimitedInRanked)
		{
			return;
		}
		bool flag = KIDManager.HasPermissionToUseFeature(EKIDFeatures.Groups) && KIDManager.HasPermissionToUseFeature(EKIDFeatures.Multiplayer);
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			if (FriendshipGroupDetection.Instance.IsInParty)
			{
				if (FriendshipGroupDetection.Instance.IsPartyWithinCollider(friendJoinCollider))
				{
					OnGroupJoinButtonPress(0, friendJoinCollider);
					break;
				}
				FriendshipGroupDetection.Instance.LeaveParty();
				DisconnectAfterDelay(1f);
			}
			else
			{
				NetworkSystem.Instance.ReturnToSinglePlayer();
			}
			break;
		case GorillaKeyboardBindings.option2:
			RequestUpdatedPermissions();
			break;
		case GorillaKeyboardBindings.enter:
			if (flag && ((!playerInVirtualStump && roomToJoin != "") || (playerInVirtualStump && roomToJoin.Length > VStumpRoomFullPrepend.Length)))
			{
				CheckAutoBanListForRoomName(roomToJoin);
			}
			break;
		case GorillaKeyboardBindings.delete:
			if (flag && ((playerInVirtualStump && roomToJoin.Length > VStumpRoomFullPrepend.Length) || (!playerInVirtualStump && roomToJoin.Length > 0)))
			{
				roomToJoin = roomToJoin.Substring(0, roomToJoin.Length - 1);
			}
			break;
		default:
		{
			if (flag && roomToJoin.Length < 10 && buttonPressed.TryGetTypedText(out var text))
			{
				roomToJoin += text;
			}
			break;
		}
		case GorillaKeyboardBindings.option3:
			break;
		}
	}

	private async void DisconnectAfterDelay(float seconds)
	{
		await Task.Delay((int)(1000f * seconds));
		await NetworkSystem.Instance.ReturnToSinglePlayer();
	}

	private void RoomScreen()
	{
		if (IsRoomLimitedInRanked)
		{
			LimitedOnlineFunctionalityScreen();
			return;
		}
		Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Groups);
		Permission permissionDataByFeature2 = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Multiplayer);
		bool item = KIDManager.CheckFeatureOptIn(EKIDFeatures.Multiplayer).hasOptedInPreviously;
		bool flag = (KIDManager.HasPermissionToUseFeature(EKIDFeatures.Groups) && KIDManager.HasPermissionToUseFeature(EKIDFeatures.Multiplayer)) & item;
		screenText.Set("");
		string text = "";
		string text2 = "";
		if (flag)
		{
			text2 = "PRESS ENTER TO JOIN OR CREATE A CUSTOM ROOM WITH THE ENTERED CODE.";
			text = GetLocalisedText("ROOM_INTRO", text2, "Room Screen");
			screenText.Append(text.TrailingSpace());
		}
		text2 = "PRESS OPTION 1 TO DISCONNECT FROM THE CURRENT ROOM.";
		text = GetLocalisedText("ROOM_OPTION", text2, "Room Screen");
		TryColorOptionNumbers(text, out var colored, (1, RoomDisconnectColor));
		screenText.Append(colored.TrailingSpace());
		if (FriendshipGroupDetection.Instance.IsInParty)
		{
			if (FriendshipGroupDetection.Instance.IsPartyWithinCollider(friendJoinCollider))
			{
				text2 = "\nYOUR GROUP WILL TRAVEL WITH YOU.";
				text = GetLocalisedText("ROOM_GROUP_TRAVEL", text2, "Room Screen");
				screenText.Append(text.TrailingSpace());
			}
			else
			{
				text2 = "\n<color=red>YOU WILL LEAVE YOUR PARTY UNLESS YOU GATHER THEM HERE FIRST!</color> ";
				text = GetLocalisedText("ROOM_PARTY_WARNING", text2, "Room Screen");
				screenText.Append(text);
			}
		}
		text2 = "\n\nCURRENT ROOM:";
		text = GetLocalisedText("ROOM_TEXT_CURRENT_ROOM", text2, "Room Screen");
		screenText.Append(text.TrailingSpace());
		if (NetworkSystem.Instance.InRoom)
		{
			screenText.Append(GetVStumpRoomDisplayName(NetworkSystem.Instance.RoomName).TrailingSpace());
			if (NetworkSystem.Instance.SessionIsPrivate)
			{
				string text3 = GameMode.ActiveGameMode?.GameModeNameRoomLabel();
				if (!string.IsNullOrEmpty(text3))
				{
					screenText.Append(text3 ?? "");
				}
			}
			text2 = "\n\nPLAYERS IN ROOM:";
			text = GetLocalisedText("PLAYERS_IN_ROOM", text2, "Room Screen");
			screenText.Append(text.TrailingSpace());
			screenText.Append(NetworkSystem.Instance.RoomPlayerCount.ToString());
		}
		else
		{
			text2 = "-NOT IN ROOM-";
			text = GetLocalisedText("NOT_IN_ROOM", text2, "Room Screen");
			screenText.Append(text);
			text2 = "\n\nPLAYERS ONLINE:";
			text = GetLocalisedText("PLAYERS_ONLINE", text2, "Room Screen");
			screenText.Append(text.TrailingSpace());
			screenText.Append(HowManyMonke.ThisMany.ToString());
		}
		if (flag)
		{
			text2 = "\n\nROOM TO JOIN:";
			text = GetLocalisedText("ROOM_TO_JOIN", text2, "Room Screen");
			screenText.Append(text.TrailingSpace());
			screenText.Append(GetVStumpRoomDisplayName(roomToJoin));
			if (nameCheckRateLimited)
			{
				NameCheckRateLimitedMessage();
			}
			else if (roomFull)
			{
				text2 = "\n\nROOM FULL. JOIN ROOM FAILED.";
				text = GetLocalisedText("ROOM_FULL", text2, "Room Screen");
				screenText.Append(text);
			}
			else if (roomNotAllowed)
			{
				text2 = "\n\nCANNOT JOIN ROOM TYPE FROM HERE.";
				text = GetLocalisedText("ROOM_JOIN_NOT_ALLOWED", text2, "Room Screen");
				screenText.Append(text);
			}
		}
		else if (permissionDataByFeature.ManagedBy == Permission.ManagedByEnum.PROHIBITED || permissionDataByFeature2.ManagedBy == Permission.ManagedByEnum.PROHIBITED)
		{
			RoomScreen_KIdProhibited();
		}
		else
		{
			RoomScreen_Permission();
		}
	}

	private void UpdateSnakeLayout()
	{
		float num = 1f;
		float b = 0.75f;
		TMP_FontAsset tMP_FontAsset = monospaceScreenFont;
		if (tMP_FontAsset != null && tMP_FontAsset.faceInfo.pointSize > 0f)
		{
			num = tMP_FontAsset.faceInfo.lineHeight / tMP_FontAsset.faceInfo.pointSize;
			if (tMP_FontAsset.characterLookupTable != null && tMP_FontAsset.characterLookupTable.TryGetValue(35u, out var value) && value.glyph != null)
			{
				b = value.glyph.metrics.horizontalAdvance / tMP_FontAsset.faceInfo.pointSize;
			}
		}
		float num2 = SnakeScreenLineSpacing / 100f;
		float num3 = num + num2;
		float num4 = num * (float)SnakeLineHeightPercent / 100f + num2;
		int num5 = Mathf.FloorToInt(15f * num3 / Mathf.Max(0.01f, num4) + 0.001f);
		_snakeRows = Mathf.Max(5, num5 - 2);
		_snakeVerticalStepScale = Mathf.Max(0.1f, num4 / Mathf.Max(0.01f, b));
		if (_snakeGrid == null || _snakeGrid.GetLength(0) != _snakeRows)
		{
			_snakeGrid = new char[_snakeRows, 42];
		}
	}

	private float GetSnakeStepTime(Vector2Int direction)
	{
		if (direction.y == 0)
		{
			return _snakeStepTime;
		}
		return _snakeStepTime * _snakeVerticalStepScale;
	}

	private void OpenSnake()
	{
		SwitchState(ComputerState.Snake);
		ShowSnakeTitle();
		PlaySnakeSound(SnakeOpenClip);
	}

	private void EndSnakeGame(bool crashed, bool won = false)
	{
		_snakeGameState = SnakeGameState.GameOver;
		_snakeGameOverTime = Time.time;
		_snakeGameDuration = Time.time - _snakeGameStartTime;
		_snakeCrashed = crashed;
		_snakeWon = won;
		int snakeDifficulty = SnakeDifficulty;
		LoadSnakeBestScores();
		_snakeLastScores[snakeDifficulty] = _snakeScore;
		_snakeNewBestScore = _snakeScore > _snakeBestScores[snakeDifficulty];
		if (_snakeNewBestScore)
		{
			_snakeBestScores[snakeDifficulty] = _snakeScore;
			PlayerPrefs.SetInt(SnakeBestScorePrefs[snakeDifficulty], _snakeScore);
			PlayerPrefs.Save();
		}
		PlaySnakeGameOverSounds(crashed);
	}

	private void PlaySnakeSound(AudioClip clip)
	{
		PlayComputerGameSound(clip, SnakeSoundVolume);
	}

	private void PlayComputerGameSound(AudioClip clip, float volume)
	{
		if (!(clip == null))
		{
			if (_snakeAudioSource == null)
			{
				_snakeAudioSource = gameObject.AddComponent<AudioSource>();
				_snakeAudioSource.playOnAwake = false;
				_snakeAudioSource.spatialBlend = 0f;
			}
			_snakeAudioSource.GTPlayOneShot(clip, volume);
		}
	}

	private void PlaySnakeGameOverSounds(bool crashed)
	{
		StopSnakeGameOverSound();
		AudioClip clip = ((_snakeNewBestScore || _snakeWon) ? SnakeNewBestClip : SnakeGameOverClip);
		if (!crashed || SnakeCrashClip == null)
		{
			PlaySnakeSound(clip);
			return;
		}
		PlaySnakeSound(SnakeCrashClip);
		_snakeGameOverSoundRoutine = StartCoroutine(PlaySnakeSoundAfter(clip, SnakeCrashClip.length));
	}

	private IEnumerator PlaySnakeSoundAfter(AudioClip clip, float delay)
	{
		yield return new WaitForSeconds(delay);
		_snakeGameOverSoundRoutine = null;
		if (currentState == ComputerState.Snake && _snakeGameState == SnakeGameState.GameOver)
		{
			PlaySnakeSound(clip);
		}
	}

	private void StopSnakeGameOverSound()
	{
		if (_snakeGameOverSoundRoutine != null)
		{
			StopCoroutine(_snakeGameOverSoundRoutine);
			_snakeGameOverSoundRoutine = null;
		}
	}

	private void LoadSnakeBestScores()
	{
		for (int i = 0; i < _snakeBestScores.Length; i++)
		{
			if (_snakeBestScores[i] < 0)
			{
				_snakeBestScores[i] = Mathf.Max(0, PlayerPrefs.GetInt(SnakeBestScorePrefs[i], 0));
			}
		}
	}

	private void ShowSnakeTitle()
	{
		StopSnakeGameOverSound();
		LoadSnakeBestScores();
		UpdateSnakeLayout();
		_snakeBody.Clear();
		_snakeWalls.Clear();
		_snakeDirection = Vector2Int.zero;
		_snakeLastStepDirection = Vector2Int.zero;
		_snakeScore = 0;
		_snakeNewBestScore = false;
		_snakeGameState = SnakeGameState.Title;
	}

	private void ResetSnakeGame(bool hardMode)
	{
		StopSnakeGameOverSound();
		_snakeHardMode = hardMode;
		LoadSnakeBestScores();
		UpdateSnakeLayout();
		_snakeBody.Clear();
		_snakeBody.Add(new Vector2Int(21, _snakeRows / 2));
		_snakeWalls.Clear();
		_snakeDirection = Vector2Int.zero;
		_snakeLastStepDirection = Vector2Int.zero;
		_snakeScore = 0;
		_snakeNewBestScore = false;
		_snakeStepTime = (hardMode ? (SnakeStartStepTime / Mathf.Max(0.01f, SnakeHardStartSpeedMultiplier)) : SnakeStartStepTime);
		_snakeGameState = SnakeGameState.Waiting;
		SpawnSnakePellet();
	}

	private void ProcessSnakeState(GorillaKeyboardBindings buttonPressed)
	{
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.delete:
			ExitSnake();
			break;
		case GorillaKeyboardBindings.enter:
			if (_snakeGameState == SnakeGameState.GameOver)
			{
				ShowSnakeTitle();
			}
			break;
		case GorillaKeyboardBindings.one:
			if (_snakeGameState == SnakeGameState.Title || _snakeGameState == SnakeGameState.Waiting)
			{
				ResetSnakeGame(hardMode: false);
			}
			break;
		case GorillaKeyboardBindings.two:
			if (_snakeGameState == SnakeGameState.Title || _snakeGameState == SnakeGameState.Waiting)
			{
				ResetSnakeGame(hardMode: true);
			}
			break;
		case GorillaKeyboardBindings.W:
			TurnSnake(Vector2Int.down);
			break;
		case GorillaKeyboardBindings.S:
			TurnSnake(Vector2Int.up);
			break;
		case GorillaKeyboardBindings.A:
			TurnSnake(Vector2Int.left);
			break;
		case GorillaKeyboardBindings.D:
			TurnSnake(Vector2Int.right);
			break;
		}
	}

	private void ExitSnake()
	{
		StopSnakeGameOverSound();
		_snakeGameState = SnakeGameState.Title;
		_snakeBody.Clear();
		_snakeWalls.Clear();
		SwitchState(ComputerState.Games);
	}

	private void TurnSnake(Vector2Int direction)
	{
		if (_snakeGameState == SnakeGameState.Title || (_snakeGameState == SnakeGameState.GameOver && Time.time >= _snakeGameOverTime + 0.5f))
		{
			ResetSnakeGame(_snakeHardMode);
		}
		if (_snakeGameState != SnakeGameState.GameOver && !(direction == -_snakeLastStepDirection))
		{
			if (_snakeGameState == SnakeGameState.Waiting)
			{
				_snakeDirection = direction;
				_snakeGameState = SnakeGameState.Playing;
				_snakeLastStepTime = Time.time;
				_snakeGameStartTime = Time.time;
				PlaySnakeSound(SnakeStartClip);
			}
			else
			{
				_snakeDirection = direction;
			}
		}
	}

	private void UpdateSnake()
	{
		if (currentState == ComputerState.Snake)
		{
			if (_snakeGameState == SnakeGameState.GameOver && ((_snakeNewBestScore && IsSnakeNewBestVisible() != _shownSnakeNewBest) || (_snakeCrashed && IsSnakeDeadRedVisible() != _shownSnakeDeadRed)))
			{
				UpdateScreen();
			}
			else if (_snakeGameState == SnakeGameState.Playing && !(Time.time < _snakeLastStepTime + GetSnakeStepTime(_snakeDirection)))
			{
				_snakeLastStepTime = Time.time;
				StepSnake();
				UpdateScreen();
			}
		}
	}

	private void StepSnake()
	{
		Vector2Int vector2Int = _snakeBody[0] + _snakeDirection;
		_snakeLastStepDirection = _snakeDirection;
		bool flag = vector2Int.x < 0 || vector2Int.x >= 42 || vector2Int.y < 0 || vector2Int.y >= _snakeRows || _snakeWalls.Contains(vector2Int);
		bool flag2 = vector2Int == _snakePellet;
		int num = (flag2 ? _snakeBody.Count : (_snakeBody.Count - 1));
		bool flag3 = false;
		for (int i = 0; i < num; i++)
		{
			if (_snakeBody[i] == vector2Int)
			{
				flag3 = true;
				break;
			}
		}
		if (flag | flag3)
		{
			EndSnakeGame(crashed: true);
			return;
		}
		_snakeBody.Insert(0, vector2Int);
		if (!flag2)
		{
			_snakeBody.RemoveAt(_snakeBody.Count - 1);
			return;
		}
		_snakeScore++;
		PlaySnakeSound(SnakeEatClip);
		float num2 = (_snakeHardMode ? SnakeHardStepTimeMultiplier : SnakeStepTimeMultiplier);
		float a = (_snakeHardMode ? SnakeHardMinStepTime : SnakeMinStepTime);
		_snakeStepTime = Mathf.Max(a, _snakeStepTime * num2);
		if (_snakeScore >= SnakeWinScores[SnakeDifficulty])
		{
			EndSnakeGame(crashed: false, won: true);
		}
		else if (!SpawnSnakePellet())
		{
			EndSnakeGame(crashed: false);
		}
		else if (_snakeHardMode && _snakeScore % 2 == 0)
		{
			int num3 = ((_snakeScore <= 50) ? 1 : 2);
			for (int j = 0; j < num3; j++)
			{
				SpawnSnakeWall();
			}
		}
	}

	private bool SpawnSnakePellet()
	{
		if (!TryPickFreeSnakeCell(avoidPellet: false, out var picked))
		{
			return false;
		}
		_snakePellet = picked;
		return true;
	}

	private void SpawnSnakeWall()
	{
		if (TryPickFreeSnakeCell(avoidPellet: true, out var picked))
		{
			_snakeWalls.Add(picked);
		}
	}

	private bool IsInFrontOfSnake(Vector2Int cell)
	{
		if (_snakeBody.Count == 0 || _snakeDirection == Vector2Int.zero)
		{
			return false;
		}
		Vector2Int vector2Int = _snakeBody[0];
		for (int i = 0; i < 5; i++)
		{
			vector2Int += _snakeDirection;
			if (cell == vector2Int)
			{
				return true;
			}
		}
		return false;
	}

	private bool IsSnakeCellFree(Vector2Int cell, bool avoidPellet)
	{
		if (_snakeBody.Contains(cell) || _snakeWalls.Contains(cell))
		{
			return false;
		}
		if (!avoidPellet)
		{
			return true;
		}
		if (cell != _snakePellet)
		{
			return !IsInFrontOfSnake(cell);
		}
		return false;
	}

	private bool TryPickFreeSnakeCell(bool avoidPellet, out Vector2Int picked)
	{
		picked = default;
		int num = 0;
		for (int i = 0; i < _snakeRows; i++)
		{
			for (int j = 0; j < 42; j++)
			{
				if (IsSnakeCellFree(new Vector2Int(j, i), avoidPellet))
				{
					num++;
				}
			}
		}
		if (num <= 0)
		{
			return false;
		}
		int num2 = UnityEngine.Random.Range(0, num);
		for (int k = 0; k < _snakeRows; k++)
		{
			for (int l = 0; l < 42; l++)
			{
				Vector2Int vector2Int = new Vector2Int(l, k);
				if (IsSnakeCellFree(vector2Int, avoidPellet) && num2-- == 0)
				{
					picked = vector2Int;
					return true;
				}
			}
		}
		return false;
	}

	private void SnakeScreen()
	{
		if (_snakeGrid == null || (_snakeGameState != SnakeGameState.Title && _snakeBody.Count == 0))
		{
			ShowSnakeTitle();
		}
		for (int i = 0; i < _snakeRows; i++)
		{
			for (int j = 0; j < 42; j++)
			{
				_snakeGrid[i, j] = ' ';
			}
		}
		_snakeHighlights.Clear();
		_shownSnakeDeadRed = _snakeGameState == SnakeGameState.GameOver && _snakeCrashed && IsSnakeDeadRedVisible();
		_snakePelletShown = false;
		if (_snakeGameState != SnakeGameState.Title)
		{
			foreach (Vector2Int snakeWall in _snakeWalls)
			{
				_snakeGrid[snakeWall.y, snakeWall.x] = 'X';
			}
			_snakeGrid[_snakePellet.y, _snakePellet.x] = 'O';
			_snakePelletShown = true;
			for (int k = 0; k < _snakeBody.Count; k++)
			{
				Vector2Int vector2Int = _snakeBody[k];
				if (vector2Int.x >= 0 && vector2Int.x < 42 && vector2Int.y >= 0 && vector2Int.y < _snakeRows)
				{
					_snakeGrid[vector2Int.y, vector2Int.x] = ((k == 0) ? GetSnakeHeadChar() : '■');
				}
			}
		}
		if (_snakeGameState == SnakeGameState.Title || _snakeGameState == SnakeGameState.Waiting)
		{
			DrawSnakeTitle();
		}
		if (_snakeGameState == SnakeGameState.GameOver)
		{
			WriteSnakeGridCentered(_snakeRows / 2 - 2, _snakeWon ? "CONGRATULATIONS, YOU WIN!" : "GAME OVER");
			WriteSnakeGridCentered(_snakeRows / 2, "TIME: " + _snakeGameDuration.ToString("0.00", CultureInfo.InvariantCulture) + " SECS");
			if (_snakeNewBestScore)
			{
				_shownSnakeNewBest = IsSnakeNewBestVisible();
				int num = _snakeRows / 2 - 1;
				if (_shownSnakeNewBest)
				{
					int item = WriteSnakeGridCentered(num, "NEW HIGH SCORE");
					_snakeHighlights.Add((num, item, "NEW HIGH SCORE".Length));
				}
				else
				{
					WriteSnakeGridCentered(num, new string(' ', "NEW HIGH SCORE".Length));
				}
			}
			WriteSnakeGridCentered(_snakeRows / 2 + 2, "WASD: RESTART");
			WriteSnakeGridCentered(_snakeRows / 2 + 3, "ENTER: RETURN TO TITLE");
		}
		string text = " " + _snakeScore + " ";
		_snakeScreen.Clear();
		_snakeScreen.Append("<line-height=").Append(SnakeLineHeightPercent).Append("%>");
		int snakeDifficulty = SnakeDifficulty;
		string text2 = " BEST: " + _snakeBestScores[snakeDifficulty] + "  LAST: " + _snakeLastScores[snakeDifficulty] + " ";
		_snakeScreen.Append('#');
		_snakeScreen.Append(text2);
		_snakeScreen.Append('#', Mathf.Max(1, 44 - text2.Length - text.Length - 2));
		_snakeScreen.Append(text);
		_snakeScreen.Append('#');
		for (int l = 0; l < _snakeRows; l++)
		{
			_snakeScreen.Append('\n');
			_snakeScreen.Append('#');
			bool flag = false;
			for (int m = 0; m < 42; m++)
			{
				bool flag2 = _shownSnakeDeadRed && IsSnakeCell(l, m);
				if (flag2 != flag)
				{
					_snakeScreen.Append(flag2 ? SnakeDeadColorTag : "</color>");
					flag = flag2;
				}
				int snakeHighlightLength = GetSnakeHighlightLength(l, m);
				if (snakeHighlightLength > 0)
				{
					if (flag)
					{
						_snakeScreen.Append("</color>");
						flag = false;
					}
					_snakeScreen.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(SnakePelletColor)).Append('>');
					int num2 = 0;
					while (num2 < snakeHighlightLength && m < 42)
					{
						_snakeScreen.Append(_snakeGrid[l, m]);
						num2++;
						m++;
					}
					_snakeScreen.Append("</color>");
					m--;
				}
				else
				{
					char c = _snakeGrid[l, m];
					if (_snakePelletShown && l == _snakePellet.y && m == _snakePellet.x)
					{
						AppendColored(_snakeScreen, "O", SnakePelletColor);
					}
					else if (c == 'X' && _snakeWalls.Contains(new Vector2Int(m, l)))
					{
						_snakeScreen.Append(SnakeWallString);
					}
					else
					{
						_snakeScreen.Append(c);
					}
				}
			}
			if (flag)
			{
				_snakeScreen.Append("</color>");
			}
			_snakeScreen.Append('#');
		}
		_snakeScreen.Append('\n');
		string text3 = " " + SnakeDifficultyNames[snakeDifficulty] + " ";
		string text4 = ((_snakeGameState == SnakeGameState.Title || _snakeGameState == SnakeGameState.Waiting) ? " WASD: MOVE  DELETE: EXIT " : " DELETE: EXIT ");
		int num3 = 0;
		string[] snakeDifficultyNames = SnakeDifficultyNames;
		foreach (string text5 in snakeDifficultyNames)
		{
			num3 = Mathf.Max(num3, text5.Length + 2);
		}
		int num4 = Mathf.Max((44 - text4.Length) / 2, 1 + num3 + 1);
		_snakeScreen.Append('#');
		_snakeScreen.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(SnakePelletColor)).Append('>')
			.Append(text3)
			.Append("</color>");
		_snakeScreen.Append('#', num4 - 1 - text3.Length);
		_snakeScreen.Append(text4);
		_snakeScreen.Append('#', Mathf.Max(1, 44 - num4 - text4.Length));
		screenText.Set(_snakeScreen.ToString());
	}

	private void DrawSnakeTitle()
	{
		int num = _snakeRows / 2;
		int num2 = Mathf.Max(0, num - 2 - SnakeTitle.Length);
		int num3 = 0;
		while (num3 < SnakeTitle.Length && num2 < num - 1)
		{
			int item = WriteSnakeGridCentered(num2, SnakeTitle[num3]);
			_snakeHighlights.Add((num2, item, SnakeTitle[num3].Length));
			num3++;
			num2++;
		}
		if (num2 < num - 1)
		{
			WriteSnakeGridCentered(num2, "V1.1");
		}
		num2 = num + 2;
		int num4 = 0;
		while (num4 < SnakeDifficultyLines.Length && num2 < _snakeRows)
		{
			int num5 = WriteSnakeGridCentered(num2, SnakeDifficultyLines[num4]);
			_snakeHighlights.Add((num2, num5 + 6, 1));
			num4++;
			num2++;
		}
		num2++;
		if (num2 < _snakeRows)
		{
			int num6 = WriteSnakeGridCentered(num2, "PRESS WASD TO START");
			_snakeHighlights.Add((num2, num6 + "PRESS WASD TO START".IndexOf("WASD", StringComparison.Ordinal), 4));
		}
	}

	private int GetSnakeHighlightLength(int row, int column)
	{
		foreach (var (num, num2, result) in _snakeHighlights)
		{
			if (num == row && num2 == column)
			{
				return result;
			}
		}
		return 0;
	}

	private char GetSnakeHeadChar()
	{
		Vector2Int vector2Int = ((_snakeGameState == SnakeGameState.Playing || _snakeLastStepDirection == Vector2Int.zero) ? _snakeDirection : _snakeLastStepDirection);
		if (vector2Int == Vector2Int.left)
		{
			return '◄';
		}
		if (vector2Int == Vector2Int.right)
		{
			return '►';
		}
		if (vector2Int == Vector2Int.down)
		{
			return '▲';
		}
		if (vector2Int == Vector2Int.up)
		{
			return '▼';
		}
		return '■';
	}

	private bool IsSnakeDeadRedVisible()
	{
		float num = Mathf.Max(0.1f, SnakeDeadBlinkTime);
		return (Time.time - _snakeGameOverTime) % (num * 2f) < num;
	}

	private bool IsSnakeCell(int row, int column)
	{
		char c = _snakeGrid[row, column];
		if (c == '■')
		{
			return true;
		}
		if (_snakeBody.Count > 0 && _snakeBody[0].x == column && _snakeBody[0].y == row)
		{
			return c == GetSnakeHeadChar();
		}
		return false;
	}

	private int WriteSnakeGridCentered(int row, string text)
	{
		int num = Mathf.Max(0, (42 - text.Length) / 2);
		if (row < 0 || row >= _snakeRows)
		{
			return num;
		}
		for (int i = 0; i < text.Length && num + i < 42; i++)
		{
			_snakeGrid[row, num + i] = text[i];
			if (row == _snakePellet.y && num + i == _snakePellet.x)
			{
				_snakePelletShown = false;
			}
		}
		return num;
	}

	private bool IsSnakeNewBestVisible()
	{
		float num = Mathf.Max(0.1f, SnakeNewBestBlinkTime);
		return Time.time % (num * 2f) < num;
	}

	private int GetStartupFaceFrame()
	{
		float num = Mathf.Max(0.1f, startupFaceFrameTime);
		return Mathf.Min((int)(Time.time % GetStartupFaceCycleLength() / num), StartupFaceLookCycle.Length - 1);
	}

	private float GetStartupFaceCycleLength()
	{
		return Mathf.Max(0.1f, startupFaceFrameTime) * (float)StartupFaceLookCycle.Length + Mathf.Max(0f, startupFacePauseTime);
	}

	private char GetStartupFaceEye()
	{
		int num = (int)(Time.time / GetStartupFaceCycleLength());
		if (num == startupFaceEyeCycle)
		{
			return startupFaceEye;
		}
		startupFaceEyeCycle = num;
		startupFaceEye = 'O';
		float value = UnityEngine.Random.value;
		for (int i = 0; i < StartupFaceRareEyes.Length; i++)
		{
			if (value < startupFaceRareEyeChance * (float)(i + 1))
			{
				startupFaceEye = StartupFaceRareEyes[i];
				break;
			}
		}
		return startupFaceEye;
	}

	private void CollectStartupArtChoices(DateTime now)
	{
		startupArtChoices.Clear();
		foreach (StartupScreenArt startupArt in startupArts)
		{
			if (startupArt != null && startupArt.IsSeasonal && startupArt.ShowsOn(now))
			{
				startupArtChoices.Add(startupArt);
			}
		}
		if (startupArtChoices.Count > 0)
		{
			return;
		}
		startupArtChoices.Add(null);
		foreach (StartupScreenArt startupArt2 in startupArts)
		{
			if (startupArt2 != null && !startupArt2.IsSeasonal && startupArt2.ShowsOn(now))
			{
				startupArtChoices.Add(startupArt2);
			}
		}
	}

	private void PickStartupArt()
	{
		startupArtPicked = true;
		startupArt = null;
		shownStartupArtFrame = -1;
		CollectStartupArtChoices(DateTime.Now);
		if (startupArtChoices[0] != null)
		{
			startupArt = PickWeightedStartupArt(0);
		}
		else if (startupArtChoices.Count > 1 && UnityEngine.Random.value < startupArtChance)
		{
			startupArt = PickWeightedStartupArt(1);
		}
	}

	private StartupScreenArt PickWeightedStartupArt(int first)
	{
		float num = 0f;
		for (int i = first; i < startupArtChoices.Count; i++)
		{
			num += startupArtChoices[i].Weight;
		}
		float num2 = UnityEngine.Random.value * num;
		for (int j = first; j < startupArtChoices.Count; j++)
		{
			num2 -= startupArtChoices[j].Weight;
			if (num2 < 0f)
			{
				return startupArtChoices[j];
			}
		}
		return startupArtChoices[startupArtChoices.Count - 1];
	}

	private bool TryCycleStartupArt()
	{
		if (!CanCycleStartupArt)
		{
			return false;
		}
		int index = (startupArtChoices.IndexOf(startupArt) + 1) % startupArtChoices.Count;
		startupArt = startupArtChoices[index];
		shownStartupArtFrame = -1;
		UpdateScreen();
		return true;
	}

	private void AppendStartupArt(int innerWidth)
	{
		shownStartupArtFrame = startupArt.GetFrame(Time.time);
		string[] array = startupArt.Frames[shownStartupArtFrame];
		int num = innerWidth + 2;
		int count = Mathf.Max(0, (num - startupArt.Width) / 2);
		int num2 = 9 - startupArt.Height;
		for (int i = 0; i < 9; i++)
		{
			int num3 = i - num2;
			string text = ((num3 >= 0 && num3 < array.Length) ? array[num3] : string.Empty);
			if (text.Length > 42)
			{
				text = text.Substring(0, 42);
			}
			text = (new string(' ', count) + text).PadRight(num);
			AppendBorderedLineNoPadding((text.Length > num) ? text.Substring(0, num) : text);
		}
	}

	private static string GetBottomBorder(string horizontalBorder, string creator, bool showCycleHint)
	{
		string text = horizontalBorder;
		if (!string.IsNullOrEmpty(creator))
		{
			string text2 = GetLocalisedText("STARTUP_ART_BY", "ART BY {creator}", "Start Up").Trim().Replace("{creator}", creator);
			if (text2.Length + 4 <= text.Length)
			{
				text = text.Substring(0, text.Length - text2.Length - 3) + " " + text2 + " =";
			}
		}
		if (showCycleHint)
		{
			string text3 = GetLocalisedText("STARTUP_NEXT_ART", "P: CYCLE", "Start Up").Trim();
			int num = text3.Length + 3;
			if (num < text.Length && text.Substring(0, num + 1).Trim('=').Length == 0)
			{
				text = "= " + text3 + " " + text.Substring(num);
			}
		}
		return text;
	}

	private bool IsStartupPressKeyVisible()
	{
		float num = Mathf.Max(0.1f, startupPressKeyFlashInterval);
		return Time.time % num >= Mathf.Clamp(startupPressKeyFlashOffTime, 0f, num);
	}

	private void UpdateStartupScreensaver()
	{
		if (currentState == ComputerState.Startup || currentState == ComputerState.Loading || currentState == ComputerState.NameWarning || currentState == ComputerState.Snake || currentState == ComputerState.BananaWars || screenText.IsFailed)
		{
			lastKeyPressTime = Time.time;
		}
		else if (!(Time.time - lastKeyPressTime < startupScreensaverTime))
		{
			SwitchState(ComputerState.Startup);
			UpdateScreen();
		}
	}

	private void UpdateStartupScreenAnimation()
	{
		if (currentState != ComputerState.Startup)
		{
			startupArtPicked = false;
		}
		else if (!internetFailure && (((startupArt != null) ? (startupArt.GetFrame(Time.time) != shownStartupArtFrame) : (GetStartupFaceFrame() != shownStartupFaceFrame)) || IsStartupPressKeyVisible() != shownStartupPressKey))
		{
			UpdateScreen();
		}
	}

	private void GetStartupScreenText(out string header, out string players, out string pressKey)
	{
		header = "GORILLA TAG - " + version.ToUpper();
		players = GetLocalisedText("STARTUP_PLAYERS_ONLINE", "{playersOnline} PLAYERS ONLINE", "Start Up").Trim().Replace("{playersOnline}", HowManyMonke.ThisMany.ToString());
		pressKey = GetLocalisedText("WARNING_SCREEN_CONFIRMATION", "PRESS ANY KEY TO CONTINUE", "Start Up").Trim();
	}

	private static int GetBorderedInnerWidth(string header, string players, string pressKey)
	{
		return Mathf.Max(40, header.Length, players.Length, pressKey.Length, StartupFace[0].Length);
	}

	private static string GetStartupPlayersLine(string players, int width)
	{
		int num = width - players.Length - " ".Length;
		DateTime now = DateTime.Now;
		for (int i = 0; i < StartupDateTimeFormats.Length; i++)
		{
			string text = now.ToString(StartupDateTimeFormats[i], CultureInfo.InvariantCulture);
			if (text.Length <= num)
			{
				return players + (" " + text).PadLeft(width - players.Length);
			}
		}
		return players.PadRight(width);
	}

	private bool TryToggleStartupRoomCode()
	{
		if (currentState != ComputerState.Startup || screenText.IsFailed || NetworkSystem.Instance == null || !NetworkSystem.Instance.InRoom || NetworkSystem.Instance.SessionIsPrivate)
		{
			return false;
		}
		startupShowRoomCode = !startupShowRoomCode;
		UpdateScreen();
		return true;
	}

	private string GetStartupRoomLine(int width)
	{
		string text;
		if (!(NetworkSystem.Instance != null) || !NetworkSystem.Instance.InRoom)
		{
			text = GetLocalisedText("NOT_IN_ROOM", "-NOT IN ROOM-", "Start Up").Trim();
		}
		else if (NetworkSystem.Instance.SessionIsPrivate)
		{
			text = GetLocalisedText("STARTUP_ROOM_IN_PRIVATE", "IN A PRIVATE ROOM", "Start Up").Trim();
		}
		else
		{
			text = ((!startupShowRoomCode) ? GetLocalisedText("STARTUP_ROOM_IN_PUBLIC", "IN A PUBLIC ROOM", "Start Up").Trim() : (GetLocalisedText("ROOM_TEXT_CURRENT_ROOM", "CURRENT ROOM:", "Start Up").Trim().TrailingSpace() + GetVStumpRoomDisplayName(NetworkSystem.Instance.RoomName)));
		}
		if (text.Length <= width)
		{
			return text.PadRight(width);
		}
		return text.Substring(0, width);
	}

	private void StartupScreen()
	{
		GetStartupScreenText(out var header, out var players, out var pressKey);
		int borderedInnerWidth = GetBorderedInnerWidth(header, players, pressKey);
		string text = new string('=', borderedInnerWidth + 4);
		if (!startupArtPicked)
		{
			PickStartupArt();
		}
		borderedScreen.Clear();
		borderedScreen.Append(text);
		borderedLineCount = 1;
		AppendBorderedLine(header.PadRight(borderedInnerWidth));
		AppendBorderedLine(GetStartupPlayersLine(players, borderedInnerWidth));
		AppendBorderedLine(GetStartupRoomLine(borderedInnerWidth));
		if (startupArt != null)
		{
			AppendStartupArt(borderedInnerWidth);
		}
		else
		{
			AppendBorderedLine(string.Empty.PadRight(borderedInnerWidth));
			shownStartupFaceFrame = GetStartupFaceFrame();
			AppendBorderedFace(StartupFaceLookCycle[shownStartupFaceFrame].Replace('O', GetStartupFaceEye()), borderedInnerWidth);
		}
		if (KIDManager.GetActiveAccountStatus() == AgeStatusType.DIGITALMINOR)
		{
			foreach (string item in WrapBorderedText(GetLocalisedText("STARTUP_MANAGED", "YOU ARE PLAYING ON A MANAGED ACCOUNT. SOME SETTINGS MAY BE DISABLED WITHOUT PARENT OR GUARDIAN APPROVAL", "Start Up").Trim(), borderedInnerWidth))
			{
				AppendBorderedLine(CentreBorderedText(item, borderedInnerWidth));
			}
			AppendBorderedLine(string.Empty.PadRight(borderedInnerWidth));
		}
		while (borderedLineCount < 13)
		{
			AppendBorderedLine(string.Empty.PadRight(borderedInnerWidth));
		}
		shownStartupPressKey = IsStartupPressKeyVisible();
		AppendBorderedLine(shownStartupPressKey ? CentreBorderedText(pressKey, borderedInnerWidth) : string.Empty.PadRight(borderedInnerWidth));
		borderedScreen.Append("\n");
		borderedScreen.Append(GetBottomBorder(text, (startupArt != null) ? startupArt.Creator : null, CanCycleStartupArt));
		screenText.Set(borderedScreen.ToString());
	}

	private string BuildFailureScreen(string failMessage, bool disconnected)
	{
		GetStartupScreenText(out var header, out var players, out var pressKey);
		int borderedInnerWidth = GetBorderedInnerWidth(header, players, pressKey);
		string value = new string('=', borderedInnerWidth + 4);
		borderedScreen.Clear();
		borderedScreen.Append(value);
		borderedLineCount = 1;
		string[] array = failMessage.Trim().Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			List<string> list = WrapBorderedText(array[i].Trim(), borderedInnerWidth);
			if (list.Count == 0)
			{
				AppendBorderedLine(string.Empty.PadRight(borderedInnerWidth));
			}
			foreach (string item in list)
			{
				AppendBorderedLine(item.PadRight(borderedInnerWidth));
			}
		}
		int num = (disconnected ? (FailureArtDisconnected.Length + 1) : StartupFace.Length);
		while (borderedLineCount < 15 - num - 1)
		{
			AppendBorderedLine(string.Empty.PadRight(borderedInnerWidth));
		}
		if (disconnected)
		{
			AppendBorderedBlock(FailureArtDisconnected, borderedInnerWidth);
			AppendBorderedLine(string.Empty.PadRight(borderedInnerWidth));
		}
		else
		{
			AppendBorderedFace("       [ | (X) (X) | ]        ", borderedInnerWidth);
		}
		borderedScreen.Append("\n");
		borderedScreen.Append(value);
		return borderedScreen.ToString();
	}

	private void AppendBorderedLine(string paddedContent)
	{
		borderedLineCount++;
		borderedScreen.Append("\n| ");
		borderedScreen.Append(paddedContent);
		borderedScreen.Append(" |");
	}

	private void AppendBorderedLineNoPadding(string paddedContent)
	{
		borderedLineCount++;
		borderedScreen.Append("\n|");
		borderedScreen.Append(paddedContent);
		borderedScreen.Append("|");
	}

	private void AppendBorderedFace(string eyesLine, int innerWidth)
	{
		for (int i = 0; i < StartupFace.Length; i++)
		{
			string text = ((i == 4) ? eyesLine : StartupFace[i]);
			AppendBorderedLine(CentreBorderedText(text, innerWidth));
		}
	}

	private void AppendBorderedBlock(string[] lines, int innerWidth)
	{
		int num = 0;
		string[] array = lines;
		foreach (string text in array)
		{
			num = Mathf.Max(num, text.Length);
		}
		string text2 = new string(' ', Mathf.Max(0, (innerWidth - num) / 2));
		array = lines;
		foreach (string text3 in array)
		{
			string text4 = (text2 + text3).PadRight(innerWidth);
			AppendBorderedLine((text4.Length > innerWidth) ? text4.Substring(0, innerWidth) : text4);
		}
	}

	private static string CentreBorderedText(string text, int width)
	{
		int num = Mathf.Max(0, (width - text.Length) / 2);
		return text.PadLeft(text.Length + num).PadRight(width);
	}

	private static List<string> WrapBorderedText(string text, int width)
	{
		List<string> list = new List<string>();
		string text2 = string.Empty;
		string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text3 in array)
		{
			if (text2.Length > 0 && text2.Length + 1 + text3.Length > width)
			{
				list.Add(text2);
				text2 = string.Empty;
			}
			text2 = ((text2.Length > 0) ? (text2 + " " + text3) : text3);
		}
		if (text2.Length > 0)
		{
			list.Add(text2);
		}
		return list;
	}

	private void InitializeSupportState()
	{
		displaySupport = false;
	}

	private void ProcessSupportState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed == GorillaKeyboardBindings.enter)
		{
			displaySupport = true;
		}
	}

	private void SupportScreen()
	{
		screenText.Set("");
		if (displaySupport)
		{
			string text = PlayFabAuthenticator.instance.platform.ToString().ToUpper();
			string text2 = ((!(text == "PC")) ? text : "OCULUS PC");
			text = text2;
			text = GetLocalisedText(SupportPlatformKeys.TryGetValue(text, out var value) ? value : "UNKNOWN_PLATFORM", text, "Support Screen");
			string fallback = "SUPPORT";
			string localisedText = GetLocalisedText("SUPPORT_SCREEN_INTRO", fallback, "Support Screen");
			screenText.Append(localisedText);
			fallback = "\n\nPLAYER ID";
			localisedText = GetLocalisedText("SUPPORT_SCREEN_DETAILS_PLAYERID", fallback, "Support Screen");
			screenText.Append(localisedText + "  ");
			screenText.Append(PlayFabAuthenticator.instance.GetPlayFabPlayerId());
			fallback = "\nVERSION";
			localisedText = GetLocalisedText("SUPPORT_SCREEN_DETAILS_VERSION", fallback, "Support Screen");
			screenText.Append(localisedText + " ");
			screenText.Append(version.ToUpper());
			fallback = "\nPLATFORM";
			localisedText = GetLocalisedText("SUPPORT_SCREEN_DETAILS_PLATFORM", fallback, "Support Screen");
			screenText.Append(localisedText + " ");
			screenText.Append(text);
			fallback = "\nBUILD DATE";
			localisedText = GetLocalisedText("SUPPORT_SCREEN_DETAILS_BUILD_DATE", fallback, "Support Screen");
			screenText.Append(localisedText + " ");
			screenText.Append(buildDate);
			fallback = "\nSESSION ID";
			localisedText = GetLocalisedText("SUPPORT_SCREEN_DETAILS_MOTHERSHIP_SESSION_ID", fallback, "Support Screen");
			string sessionId = MothershipClientApiUnity.SessionId;
			string str = sessionId;
			int num = sessionId.LastIndexOf('-');
			if (num >= 0)
			{
				string text3 = sessionId.Substring(0, num);
				text2 = sessionId;
				int num2 = num + 1;
				str = text3 + "\n            " + text2.Substring(num2, text2.Length - num2);
			}
			screenText.Append(localisedText + " ");
			screenText.Append(str);
			if (KIDManager.KidEnabled)
			{
				fallback = "\nk-ID ACCOUNT TYPE:";
				localisedText = GetLocalisedText("SUPPORT_KID_ACCOUNT_TYPE", fallback, "Support Screen");
				screenText.Append(localisedText.TrailingSpace());
				screenText.Append(KIDManager.GetActiveAccountStatusNiceString().ToUpper());
			}
		}
		else
		{
			string fallback2 = "SUPPORT";
			string localisedText2 = GetLocalisedText("SUPPORT_SCREEN_INTRO", fallback2, "Support Screen");
			screenText.Append(localisedText2);
			fallback2 = "\n\nPRESS ENTER TO DISPLAY SUPPORT AND ACCOUNT INFORMATION";
			localisedText2 = GetLocalisedText("SUPPORT_SCREEN_INITIAL", fallback2, "Support Screen");
			screenText.Append(HighlightEnterKey(localisedText2));
			fallback2 = "\n\n\n\n<color=red>DO NOT SHARE ACCOUNT INFORMATION WITH ANYONE OTHER THAN ANOTHER AXIOM</color>";
			localisedText2 = GetLocalisedText("SUPPORT_SCREEN_INITIAL_WARNING", fallback2, "Support Screen");
			screenText.Append(localisedText2);
		}
	}

	private void InitializeTimeState()
	{
		BetterDayNightManager.instance.currentSetting = TimeSettings.Normal;
	}

	private void TimeScreen()
	{
		string fallback = "UPDATE TIME SETTINGS. (LOCALLY ONLY). \nPRESS OPTION 1 FOR NORMAL MODE. \nPRESS OPTION 2 FOR STATIC MODE. \nPRESS 1-10 TO CHANGE TIME OF DAY. \nCURRENT MODE: {currentSetting}.\nTIME OF DAY: {currentTimeOfDay}.\n";
		string localisedText = GetLocalisedText("TIME_SCREEN", fallback, "Support Screen");
		localisedText = localisedText.Replace("{currentSetting}", BetterDayNightManager.instance.currentSetting.ToString().ToUpper()).Replace("{currentTimeOfDay}", BetterDayNightManager.instance.currentTimeOfDay.ToUpper());
		screenText.Set(localisedText);
	}

	private void InitializeTroopState()
	{
		bool flag = false;
		troopToJoin = (troopName = PlayerPrefs.GetString("troopName", string.Empty));
		if (!rememberTroopQueueState)
		{
			bool flag2 = PlayerPrefs.GetInt("troopQueueActive", 0) == 1;
			bool flag3 = currentQueue != "DEFAULT" && currentQueue != "COMPETITIVE" && currentQueue != "MINIGAMES";
			if (flag2 | flag3)
			{
				currentQueue = "DEFAULT";
				PlayerPrefs.SetInt("troopQueueActive", 0);
				PlayerPrefs.SetString("currentQueue", currentQueue);
				PlayerPrefs.Save();
			}
		}
		troopQueueActive = PlayerPrefs.GetInt("troopQueueActive", 0) == 1;
		if (troopQueueActive && !IsValidTroopName(troopName))
		{
			troopQueueActive = false;
			PlayerPrefs.SetInt("troopQueueActive", troopQueueActive ? 1 : 0);
			currentQueue = "DEFAULT";
			PlayerPrefs.SetString("currentQueue", currentQueue);
			flag = true;
		}
		if (troopQueueActive)
		{
			StartCoroutine(HandleInitialTroopQueueState());
		}
		if (flag)
		{
			PlayerPrefs.Save();
		}
	}

	private IEnumerator HandleInitialTroopQueueState()
	{
		GTDev.Log("HandleInitialTroopQueueState()");
		while (!PlayFabCloudScriptAPI.IsEntityLoggedIn())
		{
			yield return null;
		}
		RequestTroopPopulation();
		while (currentTroopPopulation < 0)
		{
			yield return null;
		}
		if (currentTroopPopulation < 2)
		{
			GTDev.Log("Low population - starting in DEFAULT queue");
			JoinDefaultQueue();
		}
	}

	public void JoinTroop(string newTroopName)
	{
		if (IsValidTroopName(newTroopName))
		{
			currentTroopPopulation = -1;
			troopName = newTroopName;
			PlayerPrefs.SetString("troopName", troopName);
			if (troopQueueActive)
			{
				currentQueue = GetQueueNameForTroop(troopName);
				PlayerPrefs.SetString("currentQueue", currentQueue);
			}
			PlayerPrefs.Save();
			JoinTroopQueue();
		}
	}

	public void JoinTroopQueue()
	{
		if (IsValidTroopName(troopName))
		{
			currentTroopPopulation = -1;
			JoinQueue(GetQueueNameForTroop(troopName), isTroopQueue: true);
			RequestTroopPopulation(forceUpdate: true);
		}
	}

	private void RequestTroopPopulation(bool forceUpdate = false)
	{
		if (!PlayFabCloudScriptAPI.IsEntityLoggedIn() || !(!hasRequestedInitialTroopPopulation | forceUpdate) || nextPopulationCheckTime > Time.realtimeSinceStartup)
		{
			return;
		}
		nextPopulationCheckTime = Time.realtimeSinceStartup + troopPopulationCheckCooldown;
		hasRequestedInitialTroopPopulation = true;
		GorillaServer.Instance.ReturnQueueStats(new ReturnQueueStatsRequest
		{
			queueName = troopName
		}, (ExecuteFunctionResult result) =>
		{
			GTDev.Log("Troop pop received");
			if (((JsonObject)result.FunctionResult).TryGetValue("PlayerCount", out var value))
			{
				currentTroopPopulation = int.Parse(value.ToString());
				if (currentComputerState == ComputerState.Queue)
				{
					UpdateScreen();
				}
			}
			else
			{
				currentTroopPopulation = 0;
			}
		}, (PlayFabError error) =>
		{
			Debug.LogError($"Error requesting troop population: {error}");
			currentTroopPopulation = -1;
		});
	}

	public void LeaveTroop()
	{
		if (IsValidTroopName(troopName))
		{
			troopToJoin = troopName;
		}
		currentTroopPopulation = -1;
		troopName = string.Empty;
		PlayerPrefs.SetString("troopName", troopName);
		if (troopQueueActive)
		{
			JoinDefaultQueue();
		}
		PlayerPrefs.Save();
	}

	public string GetCurrentTroop()
	{
		if (troopQueueActive)
		{
			return troopName;
		}
		return currentQueue;
	}

	public int GetCurrentTroopPopulation()
	{
		if (troopQueueActive)
		{
			return currentTroopPopulation;
		}
		return -1;
	}

	private void ProcessTroopState(GorillaKeyboardBindings buttonPressed)
	{
		if (limitOnlineScreens)
		{
			return;
		}
		bool flag = KIDManager.HasPermissionToUseFeature(EKIDFeatures.Groups);
		bool flag2 = IsValidTroopName(troopName);
		if (flag)
		{
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.option1:
				JoinTroopQueue();
				break;
			case GorillaKeyboardBindings.option2:
				JoinDefaultQueue();
				break;
			case GorillaKeyboardBindings.option4:
				LeaveTroop();
				break;
			case GorillaKeyboardBindings.enter:
				if (!flag2)
				{
					CheckAutoBanListForTroopName(troopToJoin);
				}
				break;
			case GorillaKeyboardBindings.delete:
				if (!flag2 && troopToJoin.Length > 0)
				{
					troopToJoin = troopToJoin.Substring(0, troopToJoin.Length - 1);
				}
				break;
			default:
			{
				if (!flag2 && troopToJoin.Length < 12 && buttonPressed.TryGetTypedText(out var text))
				{
					troopToJoin += text;
				}
				break;
			}
			}
			return;
		}
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option2:
			if (_currentScreenState != EKidScreenState.Ready)
			{
				ProcessScreen_SetupKID();
			}
			else
			{
				RequestUpdatedPermissions();
			}
			break;
		case GorillaKeyboardBindings.option3:
			if (_currentScreenState == EKidScreenState.Show_OTP)
			{
				ProcessScreen_SetupKID();
			}
			break;
		case GorillaKeyboardBindings.option1:
			break;
		}
	}

	private void TroopScreen()
	{
		if (limitOnlineScreens)
		{
			LimitedOnlineFunctionalityScreen();
			return;
		}
		Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Groups);
		Permission permissionDataByFeature2 = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Multiplayer);
		bool flag = KIDManager.HasPermissionToUseFeature(EKIDFeatures.Groups) && KIDManager.HasPermissionToUseFeature(EKIDFeatures.Multiplayer);
		bool flag2 = IsValidTroopName(troopName);
		screenText.Set(string.Empty);
		string text = "";
		string text2 = "";
		if (flag)
		{
			text = "PLAY WITH A PERSISTENT GROUP ACROSS MULTIPLE ROOMS.";
			text2 = GetLocalisedText("TROOP_SCREEN_INTRO", text, "Troop Screen");
			screenText.Set(text2);
			if (!flag2)
			{
				text = " PRESS ENTER TO JOIN OR CREATE A TROOP.";
				text2 = GetLocalisedText("TROOP_SCREEN_INSTRUCTIONS", text, "Troop Screen");
				screenText.Append(text2);
			}
		}
		text = "\n\nCURRENT TROOP: ";
		text2 = GetLocalisedText("TROOP_SCREEN_CURRENT_TROOP", text, "Troop Screen");
		screenText.Append(text2.TrailingSpace());
		if (flag2)
		{
			screenText.Append(troopName ?? "");
			if (flag)
			{
				bool flag3 = currentTroopPopulation > -1;
				if (troopQueueActive)
				{
					text = "\n  -IN TROOP QUEUE-";
					text2 = GetLocalisedText("TROOP_SCREEN_IN_QUEUE", text, "Troop Screen");
					screenText.Append(text2);
					if (flag3)
					{
						text = "\n\nPLAYERS IN TROOP: ";
						text2 = GetLocalisedText("TROOP_SCREEN_PLAYERS_IN_TROOP", text, "Troop Screen");
						screenText.Append(text2.TrailingSpace());
						screenText.Append(Mathf.Max(1, currentTroopPopulation).ToString());
					}
					text = "\n\nPRESS OPTION 2 FOR DEFAULT QUEUE.";
					text2 = GetLocalisedText("TROOP_SCREEN_DEFAULT_QUEUE", text, "Troop Screen");
					TryColorOptionNumbers(text2, out text2, (2, TroopDefaultQueueColor));
					screenText.Append(text2);
				}
				else
				{
					text = "\n  -IN {currentQueue} QUEUE-";
					text2 = GetLocalisedText("TROOP_SCREEN_CURRENT_QUEUE", text, "Troop Screen");
					string text3 = "DEFAULT_QUEUE";
					text3 = currentQueue switch
					{
						"MINIGAMES" => "MINIGAMES_QUEUE", 
						"COMPETITIVE" => "COMPETITIVE_QUEUE", 
						_ => "DEFAULT_QUEUE", 
					};
					text = currentQueue;
					string localisedText = GetLocalisedText(text3, text, "Troop Screen");
					text2 = text2.Replace("{currentQueue}", localisedText);
					screenText.Append(text2);
					if (flag3)
					{
						text = "\n\nPLAYERS IN TROOP: ";
						text2 = GetLocalisedText("TROOP_SCREEN_PLAYERS_IN_TROOP", text, "Troop Screen");
						screenText.Append(text2.TrailingSpace());
						screenText.Append(Mathf.Max(1, currentTroopPopulation).ToString());
					}
					text = "\n\nPRESS OPTION 1 FOR TROOP QUEUE.";
					text2 = GetLocalisedText("TROOP_SCREEN_TROOP_QUEUE", text, "Troop Screen");
					TryColorOptionNumbers(text2, out text2, (1, TroopQueueColor));
					screenText.Append(text2);
				}
				text = "\nPRESS OPTION 4 TO LEAVE YOUR TROOP.";
				text2 = GetLocalisedText("TROOP_SCREEN_LEAVE", text, "Troop Screen");
				TryColorOptionNumbers(text2, out text2, (4, TroopLeaveColor));
				screenText.Append(text2);
			}
		}
		else
		{
			text = "-NOT IN TROOP-";
			text2 = GetLocalisedText("TROOP_SCREEN_NOT_IN_TROOP", text, "Troop Screen");
			screenText.Append(text2);
		}
		if (flag)
		{
			if (!flag2)
			{
				text = "\n\nTROOP TO JOIN: ";
				text2 = GetLocalisedText("TROOP_SCREEN_JOIN_TROOP", text, "Troop Screen");
				screenText.Append(text2.TrailingSpace());
				screenText.Append(troopToJoin);
				if (nameCheckRateLimited)
				{
					NameCheckRateLimitedMessage();
				}
			}
		}
		else if (permissionDataByFeature.ManagedBy == Permission.ManagedByEnum.PROHIBITED || permissionDataByFeature2.ManagedBy == Permission.ManagedByEnum.PROHIBITED)
		{
			TroopScreen_KIdProhibited();
		}
		else
		{
			TroopScreen_Permission();
		}
	}

	private void InitializeTurnState()
	{
		GorillaSnapTurn.LoadSettingsFromPlayerPrefs();
	}

	private void ProcessTurnState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed < GorillaKeyboardBindings.up)
		{
			GorillaSnapTurn.UpdateAndSaveTurnFactor((int)buttonPressed);
			return;
		}
		string text = string.Empty;
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			text = "SNAP";
			break;
		case GorillaKeyboardBindings.option2:
			text = "SMOOTH";
			break;
		case GorillaKeyboardBindings.option3:
			text = "NONE";
			break;
		}
		if (text.Length > 0)
		{
			GorillaSnapTurn.UpdateAndSaveTurnType(text);
		}
	}

	private void TurnScreen()
	{
		string fallback = "PRESS OPTION 1 TO USE SNAP TURN. PRESS OPTION 2 TO USE SMOOTH TURN. PRESS OPTION 3 TO USE NO ARTIFICIAL TURNING.";
		string text = "";
		string localisedText = GetLocalisedText("TURN_SCREEN", fallback, "Turn Screen");
		text = ((!TryColorSentences(localisedText, out var colored, TurnSnapColor, TurnSmoothColor, TurnNoTurnColor)) ? (text + localisedText.TrailingSpace()) : (text + colored + "\n\n"));
		fallback = "PRESS THE NUMBER KEYS TO CHOOSE A TURNING SPEED.";
		localisedText = GetLocalisedText("TURN_SCREEN_TURNING_SPEED", fallback, "Turn Screen");
		text = text + HighlightNumberKeys(localisedText) + "\n";
		fallback = "\n CURRENT TURN TYPE: ";
		localisedText = GetLocalisedText("TURN_SCREEN_TURN_TYPE", fallback, "Turn Screen");
		text += localisedText.TrailingSpace();
		string key = "TURN_TYPE_NO_TURN";
		switch (GorillaSnapTurn.CachedSnapTurnRef.turnType)
		{
		case "SNAP":
			key = "TURN_TYPE_SNAP_TURN";
			break;
		case "SMOOTH":
			key = "TURN_TYPE_SMOOTH_TURN";
			break;
		case "NONE":
			key = "TURN_TYPE_NO_TURN";
			break;
		default:
			Debug.LogError("[LOCALIZATION::GORILLA_COMPUTER::TURN] Could not match [" + GorillaSnapTurn.CachedSnapTurnRef.turnType + "] to any case. Defaulting to NO_TURN");
			break;
		}
		localisedText = GetLocalisedText(key, GorillaSnapTurn.CachedSnapTurnRef.turnType, "Turn Screen");
		text += localisedText;
		fallback = "\nCURRENT TURN SPEED: ";
		localisedText = GetLocalisedText("TURN_SCREEN_TURN_SPEED", fallback, "Turn Screen");
		text += localisedText.TrailingSpace();
		text += GorillaSnapTurn.CachedSnapTurnRef.turnFactor;
		screenText.Set(text);
	}

	private void InitializeVisualsState()
	{
		disableParticles = PlayerPrefs.GetString("disableParticles", "FALSE") == "TRUE";
		GorillaTagger.Instance.ShowCosmeticParticles(!disableParticles);
		instrumentVolume = PlayerPrefs.GetFloat("instrumentVolume", 0.1f);
		iobtMode = SubscriptionManager.GetSubscriptionSettingBool(SubscriptionManager.SubscriptionFeatures.IOBT);
	}

	private void ProcessVisualsState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed < GorillaKeyboardBindings.up)
		{
			instrumentVolume = (float)buttonPressed / 50f;
			PlayerPrefs.SetFloat("instrumentVolume", instrumentVolume);
			PlayerPrefs.Save();
			return;
		}
		switch (buttonPressed)
		{
		case GorillaKeyboardBindings.option1:
			disableParticles = false;
			PlayerPrefs.SetString("disableParticles", "FALSE");
			PlayerPrefs.Save();
			GorillaTagger.Instance.ShowCosmeticParticles(!disableParticles);
			break;
		case GorillaKeyboardBindings.option2:
			disableParticles = true;
			PlayerPrefs.SetString("disableParticles", "TRUE");
			PlayerPrefs.Save();
			GorillaTagger.Instance.ShowCosmeticParticles(!disableParticles);
			break;
		case GorillaKeyboardBindings.option3:
			if (SubscriptionManager.IsSubscriptionFeatureAvailable(SubscriptionManager.SubscriptionFeatures.IOBT) && GorillaIK.playerIK != null && GorillaIK.playerIK.CanUpdateIK())
			{
				SubscriptionManager.SetSubscriptionSettingValue(SubscriptionManager.SubscriptionFeatures.IOBT, (!iobtMode) ? 1 : 0);
				iobtMode = SubscriptionManager.GetSubscriptionSettingBool(SubscriptionManager.SubscriptionFeatures.IOBT);
				GorillaIK.playerIK.DelayedUpdateIK(iobtMode);
			}
			break;
		case GorillaKeyboardBindings.option4:
			if (SubscriptionManager.IsLocalSubscribed())
			{
				ToggleGoldNameTag();
			}
			break;
		case GorillaKeyboardBindings.Q:
			if (SubscriptionManager.IsSubscriptionFeatureAvailable(SubscriptionManager.SubscriptionFeatures.IOBT) && GorillaIK.playerIK != null)
			{
				GorillaIK.playerIK.CalibrateLeanOffset();
			}
			break;
		case GorillaKeyboardBindings.delete:
			if (SubscriptionManager.IsSubscriptionFeatureAvailable(SubscriptionManager.SubscriptionFeatures.IOBT) && GorillaIK.playerIK != null)
			{
				GorillaIK.playerIK.ResetLeanOffset();
			}
			break;
		}
	}

	private static void ToggleGoldNameTag()
	{
		bool subscriptionSettingBool = SubscriptionManager.GetSubscriptionSettingBool(SubscriptionManager.SubscriptionFeatures.GoldenName);
		SubscriptionManager.SetSubscriptionSettingValue(SubscriptionManager.SubscriptionFeatures.GoldenName, (!subscriptionSettingBool) ? 1 : 0);
		VRRig.LocalRig.OnSubscriptionData();
		if (GorillaScoreboardTotalUpdater.instance != null)
		{
			GorillaScoreboardTotalUpdater.instance.UpdateActiveScoreboards();
		}
	}

	private void VisualsScreen()
	{
		string fallback = "UPDATE ITEMS SETTINGS.";
		string localisedText = GetLocalisedText("VISUALS_SCREEN_INTRO", fallback, "Visuals Screen");
		screenText.Set(localisedText.TrailingSpace());
		fallback = "PRESS OPTION 1 TO ENABLE ITEM PARTICLES. PRESS OPTION 2 TO DISABLE PARTICLES. PRESS 1-10 TO CHANGE INSTRUMENT VOLUME FOR OTHER PLAYERS.";
		localisedText = GetLocalisedText("VISUALS_SCREEN_OPTIONS", fallback, "Visuals Screen");
		TryColorSentences(localisedText, out var colored, ItemsParticlesOnColor, ItemsParticlesOffColor, Color.clear);
		screenText.Append(HighlightVolumeRange(colored));
		fallback = "\n\nITEM PARTICLES ON:";
		localisedText = GetLocalisedText("VISUALS_SCREEN_CURRENT", fallback, "Visuals Screen");
		screenText.Append(localisedText.TrailingSpace());
		string text = (disableParticles ? "FALSE" : "TRUE");
		localisedText = GetLocalisedText(text, text, "Visuals Screen");
		screenText.Append(localisedText);
		fallback = "\nINSTRUMENT VOLUME:";
		localisedText = GetLocalisedText("VISUALS_SCREEN_VOLUME", fallback, "Visuals Screen");
		screenText.Append(localisedText.TrailingSpace());
		screenText.Append(Mathf.CeilToInt(instrumentVolume * 50f).ToString());
		if (SubscriptionManager.IsSubscriptionFeatureAvailable(SubscriptionManager.SubscriptionFeatures.IOBT))
		{
			IobtSettingsScreen();
		}
		if (SubscriptionManager.IsLocalSubscribed())
		{
			fallback = "PRESS OPTION 4 TO TOGGLE GOLD NAME TAG:";
			localisedText = GetLocalisedText("VISUALS_SCREEN_GOLD_NAME_TAG", fallback, "Visuals Screen");
			TryColorOptionNumbers(localisedText, out localisedText, (4, ItemsGoldNameTagColor));
			screenText.Append("\n\n" + localisedText.TrailingSpace());
			text = (SubscriptionManager.GetSubscriptionSettingBool(SubscriptionManager.SubscriptionFeatures.GoldenName) ? "TRUE" : "FALSE");
			screenText.Append(GetLocalisedText(text, text, "Visuals Screen"));
		}
	}

	private void IobtSettingsScreen()
	{
		TryColorOptionNumbers("\n\nPRESS OPTION 3 TO TOGGLE IOBT:", out var colored, (3, ItemsIobtColor));
		screenText.Append(colored.TrailingSpace());
		iobtMode = SubscriptionManager.GetSubscriptionSettingBool(SubscriptionManager.SubscriptionFeatures.IOBT);
		string text = (iobtMode ? "TRUE" : "FALSE");
		colored = GetLocalisedText(text, text, "Visuals Screen");
		screenText.Append(colored);
		colored = HighlightPhrase(HighlightPhrase("\n-PRESS Q TO CALIBRATE / DELETE TO RESET", calibrateKeyPhrase), resetKeyPhrase);
		screenText.Append(colored);
	}

	private void InitializeVoiceState()
	{
		Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Voice_Chat);
		string text = PlayerPrefs.GetString("voiceChatOn", "");
		string defaultValue = "FALSE";
		switch (permissionDataByFeature.ManagedBy)
		{
		case Permission.ManagedByEnum.PLAYER:
			if (string.IsNullOrEmpty(text))
			{
				defaultValue = (permissionDataByFeature.Enabled ? "TRUE" : "FALSE");
			}
			else
			{
				defaultValue = text;
			}
			break;
		case Permission.ManagedByEnum.GUARDIAN:
			if (permissionDataByFeature.Enabled)
			{
				text = (string.IsNullOrEmpty(text) ? "FALSE" : text);
				defaultValue = text;
			}
			else
			{
				defaultValue = "FALSE";
			}
			break;
		case Permission.ManagedByEnum.PROHIBITED:
			defaultValue = "FALSE";
			break;
		}
		voiceChatOn = PlayerPrefs.GetString("voiceChatOn", defaultValue);
		if (KIDManager.CurrentSession == null && PlayFabAuthenticator.instance.GetSafety() && voiceChatOn == "TRUE")
		{
			voiceChatOn = "FALSE";
		}
	}

	private void MuteAllVoices()
	{
		voiceChatOn = "OFF";
		PlayerPrefs.SetString("voiceChatOn", voiceChatOn);
		PlayerPrefs.Save();
	}

	private void ProcessVoiceState(GorillaKeyboardBindings buttonPressed)
	{
		if (KIDManager.HasPermissionToUseFeature(EKIDFeatures.Voice_Chat))
		{
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.option1:
				SetVoice(setting: true);
				break;
			case GorillaKeyboardBindings.option2:
				SetVoice(setting: false);
				break;
			case GorillaKeyboardBindings.option4:
				MuteAllVoices();
				break;
			}
		}
		else
		{
			switch (buttonPressed)
			{
			case GorillaKeyboardBindings.option2:
				if (_currentScreenState != EKidScreenState.Ready)
				{
					ProcessScreen_SetupKID();
				}
				else
				{
					RequestUpdatedPermissions();
				}
				break;
			case GorillaKeyboardBindings.option3:
				if (_currentScreenState != EKidScreenState.Show_OTP)
				{
					return;
				}
				ProcessScreen_SetupKID();
				break;
			}
		}
		RigContainer.RefreshAllRigVoices();
	}

	private void VoiceScreen()
	{
		Permission permissionDataByFeature = KIDManager.GetPermissionDataByFeature(EKIDFeatures.Voice_Chat);
		if (KIDManager.HasPermissionToUseFeature(EKIDFeatures.Voice_Chat))
		{
			string fallback = "CHOOSE WHICH TYPE OF VOICE YOU WANT TO HEAR AND SPEAK.";
			string localisedText = GetLocalisedText("VOICE_CHAT_SCREEN_INTRO", fallback, "Voice Screen");
			screenText.Set(localisedText);
			fallback = "\nPRESS OPTION 1 = HUMAN VOICES.\nPRESS OPTION 2 = MONKE VOICES.";
			localisedText = GetLocalisedText("VOICE_CHAT_SCREEN_OPTIONS", fallback, "Voice Screen");
			TryColorSentences(localisedText, out var colored, VoiceHumanColor, VoiceMonkeColor);
			screenText.Append(colored);
			fallback = "PRESS OPTION 4 = MUTE ALL VOICES.";
			localisedText = GetLocalisedText("VOICE_CHAT_SCREEN_MUTE_ALL", fallback, "Voice Screen");
			TryColorSentences(localisedText, out colored, VoiceMuteAllColor);
			screenText.Append("\n" + colored.Trim());
			fallback = "\n\nVOICE TYPE:";
			localisedText = GetLocalisedText("VOICE_CHAT_SCREEN_CURRENT", fallback, "Voice Screen");
			screenText.Append(localisedText.TrailingSpace());
			string key;
			if (voiceChatOn == "TRUE")
			{
				key = "VOICE_OPTION_HUMAN";
			}
			else
			{
				key = ((voiceChatOn == "FALSE") ? "VOICE_OPTION_MONKE" : "VOICE_OPTION_OFF");
			}
			if (voiceChatOn == "TRUE")
			{
				fallback = "HUMAN";
			}
			else
			{
				fallback = ((voiceChatOn == "FALSE") ? "MONKE" : "OFF");
			}
			localisedText = GetLocalisedText(key, fallback, "Voice Screen");
			screenText.Append(localisedText);
		}
		else if (permissionDataByFeature.ManagedBy == Permission.ManagedByEnum.PROHIBITED)
		{
			VoiceScreen_KIdProhibited();
		}
		else
		{
			VoiceScreen_Permission();
		}
	}

	private void InitializeKIdState()
	{
		KIDManager.RegisterSessionUpdateCallback_AnyPermission(OnSessionUpdate_GorillaComputer);
	}

	private void UpdateKidState()
	{
		_currentScreenState = EKidScreenState.Ready;
	}

	private void RequestUpdatedPermissions()
	{
		if (KIDManager.KidEnabledAndReady && !_waitingForUpdatedSession && !(Time.realtimeSinceStartup < _nextUpdateAttemptTime))
		{
			_waitingForUpdatedSession = true;
			UpdateSession();
		}
	}

	private async void UpdateSession()
	{
		_nextUpdateAttemptTime = Time.realtimeSinceStartup + _updateAttemptCooldown;
		await KIDManager.UpdateSession();
		_waitingForUpdatedSession = false;
	}

	private void OnSessionUpdate_GorillaComputer()
	{
		UpdateKidState();
		UpdateScreen();
	}

	private void ProcessScreen_SetupKID()
	{
		if (!KIDManager.KidEnabledAndReady)
		{
			Debug.LogError("[KID] Unable to start k-ID Flow. Kid is disabled");
		}
	}

	private bool GuardianConsentMessage(string setupKIDButtonName, string featureDescription)
	{
		string fallback = "PARENT/GUARDIAN PERMISSION REQUIRED TO ";
		string localisedText = GetLocalisedText("KID_PERMISSION_NEEDED", fallback, "K-ID Permission Screen");
		screenText.Append(localisedText);
		screenText.Append(featureDescription + "!");
		if (_waitingForUpdatedSession)
		{
			fallback = "\n\nWAITING FOR PARENT/GUARDIAN CONSENT!";
			localisedText = GetLocalisedText("KID_WAITING_PERMISSION", fallback, "K-ID Permission Screen");
			screenText.Append(localisedText);
			return true;
		}
		if (Time.realtimeSinceStartup >= _nextUpdateAttemptTime)
		{
			fallback = "\n\nPRESS OPTION 2 TO REFRESH PERMISSIONS!";
			localisedText = GetLocalisedText("KID_REFRESH_PERMISSIONS", fallback, "K-ID Permission Screen");
			screenText.Append(localisedText);
		}
		else
		{
			fallback = "CHECK AGAIN IN {time} SECONDS!";
			localisedText = GetLocalisedText("KID_CHECK_AGAIN_COOLDOWN", fallback, "K-ID Permission Screen");
			localisedText = localisedText.Replace("{time}", ((int)(_nextUpdateAttemptTime - Time.realtimeSinceStartup)).ToString());
			screenText.Append(localisedText);
		}
		return false;
	}

	private void ProhibitedMessage(string verb)
	{
		_ = "\n\nYOU ARE NOT ALLOWED TO " + verb + " IN YOUR JURISDICTION.";
		string localisedText = GetLocalisedText("KID_PROHIBITED_MESSAGE", "SET CUSTOM NICKNAMES", "Name Screen");
		localisedText = localisedText.Replace("{verb}", verb);
		screenText.Append(localisedText);
	}

	private void RoomScreen_Permission()
	{
		if (!KIDManager.KidEnabled)
		{
			string fallback = "YOU CANNOT USE THE PRIVATE ROOM FEATURE RIGHT NOW";
			string localisedText = GetLocalisedText("ROOM_SCREEN_DISABLED", fallback, "Room Screen");
			screenText.Set(localisedText);
		}
		else
		{
			screenText.Set("");
			string fallback2 = "CREATE OR JOIN PRIVATE ROOMS";
			string localisedText2 = GetLocalisedText("ROOM_SCREEN_KID_PROHIBITED_VERB", fallback2, "Room Screen");
			GuardianConsentMessage("OPTION 3", localisedText2);
		}
	}

	private void RoomScreen_KIdProhibited()
	{
		string fallback = "CREATE OR JOIN PRIVATE ROOMS";
		string localisedText = GetLocalisedText("ROOM_SCREEN_KID_PROHIBITED_VERB", fallback, "Room Screen");
		ProhibitedMessage(localisedText);
	}

	private void VoiceScreen_Permission()
	{
		string fallback = "VOICE TYPE: \"MONKE\"\n\n";
		string localisedText = GetLocalisedText("VOICE_SCREEN_KID_CURRENT_VOICE", fallback, "Voice Screen");
		screenText.Set(localisedText);
		if (!KIDManager.KidEnabled)
		{
			fallback = "YOU CANNOT USE THE HUMAN VOICE TYPE FEATURE RIGHT NOW";
			localisedText = GetLocalisedText("VOICE_SCREEN_DISABLED", fallback, "Voice Screen");
			screenText.Append(localisedText);
		}
		else
		{
			fallback = "ENABLE HUMAN VOICE CHAT";
			localisedText = GetLocalisedText("MIC_SCREEN_GUARDIAN_FEATURE_DESC", fallback, "Voice Screen");
			GuardianConsentMessage("OPTION 3", localisedText);
		}
	}

	private void VoiceScreen_KIdProhibited()
	{
		string fallback = "USE THE VOICE CHAT";
		string localisedText = GetLocalisedText("VOICE_SCREEN_KID_PROHIBITED_VERB", fallback, "Voice Screen");
		ProhibitedMessage(localisedText);
	}

	private void MicScreen_Permission()
	{
		screenText.Set("");
		string fallback = "ENABLE HUMAN VOICE CHAT";
		string localisedText = GetLocalisedText("MIC_SCREEN_GUARDIAN_FEATURE_DESC", fallback, "Mic Screen");
		GuardianConsentMessage("OPTION 3", localisedText);
	}

	private void MicScreen_KIdProhibited()
	{
		VoiceScreen_KIdProhibited();
	}

	private void NameScreen_Permission()
	{
		if (!KIDManager.KidEnabled)
		{
			string fallback = "YOU CANNOT USE THE CUSTOM NICKNAME FEATURE RIGHT NOW";
			string localisedText = GetLocalisedText("NAME_SCREEN_DISABLED", fallback, "K-ID Permission Screen");
			screenText.Append(localisedText);
		}
		else
		{
			screenText.Set("");
			string localisedText2 = GetLocalisedText("NAME_SCREEN_KID_PROHIBITED_VERB", "SET CUSTOM NICKNAMES", "Name Screen");
			GuardianConsentMessage("OPTION 3", localisedText2);
		}
	}

	private void NameScreen_KIdProhibited()
	{
		string localisedText = GetLocalisedText("NAME_SCREEN_KID_PROHIBITED_VERB", "SET CUSTOM NICKNAMES", "Name Screen");
		ProhibitedMessage(localisedText);
	}

	private void OnKIDSessionUpdated_CustomNicknames(bool showCustomNames, Permission.ManagedByEnum managedBy)
	{
		bool flag = (showCustomNames || managedBy == Permission.ManagedByEnum.PLAYER) && managedBy != Permission.ManagedByEnum.PROHIBITED;
		SetComputerSettingsBySafety(!flag, new ComputerState[1] { ComputerState.Name }, shouldHide: false);
		int num = PlayerPrefs.GetInt(NameTagPlayerPref, -1);
		bool flag2 = num > 0;
		switch (managedBy)
		{
		case Permission.ManagedByEnum.GUARDIAN:
			NametagsEnabled = showCustomNames && (flag2 || num == -1);
			break;
		case Permission.ManagedByEnum.PLAYER:
			if (showCustomNames)
			{
				NametagsEnabled = num == -1 || flag2;
			}
			else
			{
				NametagsEnabled = num != -1 && flag2;
			}
			break;
		case Permission.ManagedByEnum.PROHIBITED:
			NametagsEnabled = false;
			break;
		}
		if (NametagsEnabled)
		{
			NetworkSystem.Instance.SetMyNickName(savedName);
		}
		onNametagSettingChangedAction?.Invoke(NametagsEnabled);
	}

	private void TroopScreen_Permission()
	{
		screenText.Set("");
		if (!KIDManager.KidEnabled)
		{
			string localisedText = GetLocalisedText("TROOP_SCREEN_DISABLED", "YOU CANNOT USE THE TROOPS FEATURE RIGHT NOW", "Name Screen");
			screenText.Append(localisedText);
		}
		else
		{
			string localisedText2 = GetLocalisedText("TROOP_SCREEN_KID_DESC", "JOIN TROOPS", "Name Screen");
			GuardianConsentMessage("OPTION 3", localisedText2);
		}
	}

	private void TroopScreen_KIdProhibited()
	{
		string localisedText = GetLocalisedText("TROOP_SCREEN_KID_PROHIBITED_VERB", "CREATE OR JOIN TROOPS", "Name Screen");
		ProhibitedMessage(localisedText);
	}

	private void ProcessKIdState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed == GorillaKeyboardBindings.option1 && _currentScreenState == EKidScreenState.Ready)
		{
			RequestUpdatedPermissions();
		}
	}

	private void KIdScreen()
	{
		if (KIDManager.KidEnabledAndReady)
		{
			if (!KIDManager.HasSession)
			{
				GuardianConsentMessage("OPTION 3", "");
			}
			else
			{
				KIdScreen_DisplayPermissions();
			}
		}
	}

	private void KIdScreen_DisplayPermissions()
	{
		AgeStatusType activeAccountStatus = KIDManager.GetActiveAccountStatus();
		string text = ((!KIDManager.InitialisationSuccessful) ? "NOT READY" : activeAccountStatus.ToString());
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("k-ID Account Status:\t" + text);
		if (activeAccountStatus == 0)
		{
			stringBuilder.AppendLine("\nPress 'OPTION 1' to get permissions!");
			screenText.Set(stringBuilder.ToString());
			return;
		}
		if (_waitingForUpdatedSession)
		{
			stringBuilder.AppendLine("\nWAITING FOR PARENT/GUARDIAN CONSENT!");
			screenText.Set(stringBuilder.ToString());
			return;
		}
		stringBuilder.AppendLine("\nPermissions:");
		List<Permission> allPermissionsData = KIDManager.GetAllPermissionsData();
		int count = allPermissionsData.Count;
		int num = 1;
		for (int i = 0; i < count; i++)
		{
			if (Enumerable.Contains(_interestedPermissionNames, allPermissionsData[i].Name))
			{
				string text2 = (allPermissionsData[i].Enabled ? "<color=#85ffa5>" : "<color=\"RED\">");
				stringBuilder.AppendLine("[" + num + "] " + text2 + allPermissionsData[i].Name + "</color>");
				num++;
			}
		}
		stringBuilder.AppendLine("\nTO REFRESH PERMISSIONS PRESS OPTION 1!");
		screenText.Set(stringBuilder.ToString());
	}

	private string GetLocalisedLanguageScreen()
	{
		return GetLanguageScreenLocalisation();
	}

	private void GetLangaugesList(ref string langStr)
	{
		_languagesDisplaySB.Clear();
		int maxLength = 12;
		int num = 3;
		int num2 = 0;
		StringBuilder stringBuilder = new StringBuilder();
		foreach (KeyValuePair<int, Locale> allBinding in LocalisationManager.GetAllBindings())
		{
			num2++;
			string text = LocalisationManager.LocaleToFriendlyString(allBinding.Value).ToUpper();
			string value = HighlightNumber(allBinding.Key.ToString()) + " " + text;
			stringBuilder.Append(value);
			int remainingChars = GetRemainingChars(text, maxLength);
			stringBuilder.Append(' ', remainingChars);
			if (num2 >= num)
			{
				_languagesDisplaySB.AppendLine(stringBuilder.ToString());
				stringBuilder.Clear();
				num2 = 0;
			}
		}
		_languagesDisplaySB.AppendLine(stringBuilder.ToString());
		langStr = langStr + _languagesDisplaySB.ToString() + "\n";
	}

	private int GetRemainingChars(string value, int maxLength)
	{
		int num = 0;
		if (value == "日本語")
		{
			return (LocalisationManager.CurrentLanguage.Identifier.Code == "ja") ? 7 : 7;
		}
		return Mathf.Clamp(maxLength - value.Length, 0, maxLength);
	}

	private string GetLanguageScreenLocalisation()
	{
		string text = "";
		string localisedText = GetLocalisedText("LANG_SCREEN_TITLE", "CHOOSE YOUR LANGUAGE\n", "Language Screen");
		text += localisedText;
		GetLangaugesList(ref text);
		localisedText = GetLocalisedText("LANG_SCREEN_INSTRUCTIONS", "PRESS NUMBER KEYS TO CHOOSE A LANGUAGE\n", "Language Screen");
		text += HighlightNumberKeys(localisedText);
		localisedText = GetLocalisedText("LANG_SCREEN_CURRENT_LANGUAGE", "CURRENT LANGUAGE: ", "Language Screen");
		return text + localisedText.TrailingSpace() + LocalisationManager.LocaleToFriendlyString().ToUpper();
	}

	private static string GetLocalisedText(string key, string fallback, string context)
	{
		Locale currentLanguage = LocalisationManager.CurrentLanguage;
		if (localisedTextCacheLocale != currentLanguage)
		{
			localisedTextCache.Clear();
			localisedTextCacheLocale = currentLanguage;
		}
		if (key != null && localisedTextCache.TryGetValue(key, out var value))
		{
			return value;
		}
		if (!LocalisationManager.TryGetKeyForCurrentLocale(key, out var result, fallback))
		{
			return result;
		}
		if (key != null)
		{
			localisedTextCache[key] = result;
		}
		return result;
	}

	private void InitializeLanguageState()
	{
		_previousLocalisationSetting = LocalisationManager.CurrentLanguage;
		LocalisationManager.RegisterOnLanguageChanged(OnLanguageChanged);
	}

	private void LanguageScreen()
	{
		screenText.Set(GetLocalisedLanguageScreen());
	}

	private void ProcessLanguageState(GorillaKeyboardBindings buttonPressed)
	{
		if (buttonPressed.FromNumberBindingToInt(out var result) && LocalisationManager.TryGetLocaleBinding(result, out var loc))
		{
			LocalisationManager.Instance.OnLanguageButtonPressed(loc.Identifier.Code, saveLanguage: true);
			RefreshFunctionNames();
		}
	}

	private void OnLanguageChanged()
	{
		if (_previousLocalisationSetting == LocalisationManager.CurrentLanguage)
		{
			Debug.Log("[LOCALISATION::GORILLA_COMPUTER] Language changed, but no different to previous setting [" + _previousLocalisationSetting.ToString() + "]");
			return;
		}
		_previousLocalisationSetting = LocalisationManager.CurrentLanguage;
		RefreshFunctionNames();
	}

	private void RefreshFunctionNames()
	{
		FunctionNames.Clear();
		functionListTextDirty = true;
		FunctionsCount = OrderList.Count;
		highestCharacterCount = int.MinValue;
		OrderList.ForEach((StateOrderItem s) =>
		{
			string text = s.GetName();
			if (text.Length > highestCharacterCount)
			{
				highestCharacterCount = text.Length;
			}
			FunctionNames.Add(text);
		});
		for (int num = 0; num < FunctionsCount; num++)
		{
			int num2 = highestCharacterCount - FunctionNames[num].Length;
			for (int num3 = 0; num3 < num2; num3++)
			{
				FunctionNames[num] += " ";
			}
		}
	}
}
