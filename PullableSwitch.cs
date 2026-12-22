using GorillaExtensions;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

[AddComponentMenu("GorillaTag/Environment/Pullable Switch")]
public class PullableSwitch : HoldableObject
{
	[Header("Network State")]
	[SerializeField]
	private XSceneRef stateRef;

	[Header("Geometry")]
	[Tooltip("Rotates around its local X axis. Defaults to this transform.")]
	[SerializeField]
	private Transform pivot;

	[Tooltip("The handle sticks out radially along the pivot's local +Y (perpendicular to the hinge). The hand can slide along it between this distance from the hinge...")]
	[SerializeField]
	private float handleMinRadius = 0.2f;

	[Tooltip("...and this distance from the hinge.")]
	[SerializeField]
	private float handleMaxRadius = 0.35f;

	[Tooltip("Offset of the handle along the hinge axis (pivot local X).")]
	[SerializeField]
	private float handleAxisOffset;

	[Tooltip("Angle of the fully-down position, in degrees from up.")]
	[SerializeField]
	[Range(1f, 359f)]
	private float downAngle = 180f;

	[Tooltip("Snap down once the holder pulls within this many degrees of downAngle.")]
	[SerializeField]
	private float snapDownThreshold = 15f;

	[Tooltip("Release the switch if the real hand gets further than this from the handle. 0 = never.")]
	[SerializeField]
	private float maxHandSnapDistance = 0.3f;

	[Tooltip("Degrees per second the handle moves back to its rest position (up, or down) when nobody is holding it. 0 = instant.")]
	[SerializeField]
	private float settleSpeed = 540f;

	[Header("Haptics")]
	[Tooltip("Vibration while the local player moves the handle, per 30 degrees moved in a frame (as on BatteryChargerCrank).")]
	[SerializeField]
	private float moveVibrationAmplitude = 0.6f;

	[SerializeField]
	private float snapHapticStrength = 0.5f;

	[SerializeField]
	private float snapHapticDuration = 0.1f;

	[Header("Move Event")]
	[Tooltip("onMove fires when the handle turns faster than this many degrees per second.")]
	[SerializeField]
	private float moveEventMinSpeed = 30f;

	[Tooltip("Seconds after onMove fires before it can fire again.")]
	[SerializeField]
	private float moveEventCooldown = 3f;

	[Header("Events")]
	[Tooltip("Someone holding the handle started moving it (not when it settles back on its own). Fires on every client, at most once per moveEventCooldown.")]
	public UnityEvent onMove;

	[Tooltip("Local player grabbed the handle.")]
	public UnityEvent onGrab;

	[Tooltip("Local player let go of the handle (including when it snaps down).")]
	public UnityEvent onRelease;

	[Tooltip("Switch snapped down. Fires on every client, including players joining while it's down.")]
	public UnityEvent onSwitchedDown;

	[Tooltip("The local player pulled the switch down. Fires only on the puller's machine, after onSwitchedDown.")]
	public UnityEvent onPulledDownLocally;

	[Tooltip("Switch was reset back up. Fires on every client.")]
	public UnityEvent onSwitchedUp;

	[Tooltip("Someone called NotifyPullSuccess. Fires on every client.")]
	public UnityEvent onPullSuccess;

	[Tooltip("Someone called NotifyPullFailure. Fires on every client.")]
	public UnityEvent onPullFailure;

	private PullableSwitchState state;

	private Quaternion baseLocalRotation;

	private float currentAngle;

	private bool isHeld;

	private bool isHeldLeftHand;

	private float nextMoveEventTime;

	private float angleAtLastLateUpdate;

	private bool EditorStateNotFound => false;

	public bool IsDown
	{
		get
		{
			if (state != null)
			{
				return state.IsDown;
			}
			return false;
		}
	}

	public float CurrentAngle => currentAngle;

	private void Awake()
	{
		if (pivot == null)
		{
			pivot = transform;
		}
		baseLocalRotation = pivot.localRotation;
		if (handleMaxRadius < handleMinRadius)
		{
			float num = handleMaxRadius;
			float num2 = handleMinRadius;
			handleMinRadius = num;
			handleMaxRadius = num2;
		}
		snapDownThreshold = Mathf.Clamp(snapDownThreshold, 0f, downAngle);
	}

	private void OnEnable()
	{
		if (stateRef.TryResolve(out PullableSwitchState result) && result != null)
		{
			Bind(result);
		}
		else
		{
			stateRef.AddCallbackOnLoad(OnStateSceneLoaded);
		}
	}

	private void OnDisable()
	{
		stateRef.RemoveCallbackOnLoad(OnStateSceneLoaded);
		if (isHeld)
		{
			ReleaseFromHand();
		}
		Unbind();
	}

	private void OnStateSceneLoaded()
	{
		if (stateRef.TryResolve(out PullableSwitchState result) && result != null)
		{
			Bind(result);
		}
	}

	private void Bind(PullableSwitchState newState)
	{
		if (!(state == newState))
		{
			Unbind();
			state = newState;
			state.onDownChanged += OnDownChanged;
			state.onPullResult += OnPullResult;
			SetAngle(state.IsDown ? downAngle : 0f);
			angleAtLastLateUpdate = currentAngle;
		}
	}

	private void Unbind()
	{
		if (!(state == null))
		{
			state.onDownChanged -= OnDownChanged;
			state.onPullResult -= OnPullResult;
			state = null;
		}
	}

	private void Update()
	{
		if (!(state == null) && isHeld)
		{
			if (!state.IsHeldLocally)
			{
				ForceDropLocal();
			}
			else
			{
				UpdateLocalHeld();
			}
		}
	}

	private void LateUpdate()
	{
		if (!(state == null))
		{
			if (!isHeld)
			{
				UpdateUnheldAngle();
			}
			if (isHeld || state.IsHeldByAnyone)
			{
				CheckMoveEvent(angleAtLastLateUpdate);
			}
			angleAtLastLateUpdate = currentAngle;
		}
	}

	private void UpdateUnheldAngle()
	{
		if (state.IsHeldByAnyone && !state.IsHeldLocally)
		{
			VRRig vRRig = PullableSwitchState.FindRigForActor(state.HolderActorNr);
			if (vRRig != null)
			{
				UpdateFromRemoteHand(vRRig, state.HolderIsLeftHand);
				return;
			}
		}
		Settle();
	}

	private void CheckMoveEvent(float previousAngle)
	{
		if (!(Time.time < nextMoveEventTime) && !(Time.deltaTime <= 0f) && !(Mathf.Abs(currentAngle - previousAngle) / Time.deltaTime < moveEventMinSpeed))
		{
			nextMoveEventTime = Time.time + moveEventCooldown;
			onMove?.Invoke();
		}
	}

	private void UpdateLocalHeld()
	{
		Transform controllerTransform = GTPlayer.Instance.GetControllerTransform(isHeldLeftHand);
		Vector3 position = controllerTransform.position;
		Vector3 vector = pivot.InverseTransformPoint(position);
		float magnitude = new Vector2(vector.y, vector.z).magnitude;
		float num = currentAngle;
		SetAngle(ComputeAngle(position));
		float num2 = currentAngle - num;
		Vector3 vector2 = pivot.TransformPoint(new Vector3(handleAxisOffset, Mathf.Clamp(magnitude, handleMinRadius, handleMaxRadius), 0f));
		if (maxHandSnapDistance > 0f && (position - vector2).IsLongerThan(maxHandSnapDistance))
		{
			ReleaseFromHand();
			return;
		}
		controllerTransform.position = vector2;
		if (num2 != 0f)
		{
			GorillaTagger.Instance.DoVibration(isHeldLeftHand ? XRNode.LeftHand : XRNode.RightHand, Mathf.Abs(num2 / 30f) * moveVibrationAmplitude, Time.deltaTime);
		}
		if (currentAngle >= downAngle - snapDownThreshold)
		{
			PullDown();
		}
	}

	private void UpdateFromRemoteHand(VRRig rig, bool leftHand)
	{
		VRMap vRMap = (leftHand ? rig.leftHand : rig.rightHand);
		Vector3 extrapolatedControllerPosition = vRMap.GetExtrapolatedControllerPosition();
		extrapolatedControllerPosition -= vRMap.rigTarget.rotation * GTPlayer.Instance.GetHandOffset(leftHand) * rig.scaleFactor;
		SetAngle(ComputeAngle(extrapolatedControllerPosition));
	}

	private void Settle()
	{
		float num = (state.IsDown ? downAngle : 0f);
		if (currentAngle != num)
		{
			SetAngle((settleSpeed > 0f) ? Mathf.MoveTowards(currentAngle, num, settleSpeed * Time.deltaTime) : num);
		}
	}

	private float ComputeAngle(Vector3 worldPos)
	{
		Vector3 vector = Quaternion.AngleAxis(currentAngle, Vector3.right) * pivot.InverseTransformPoint(worldPos);
		float target = Mathf.Atan2(vector.z, vector.y) * 57.29578f;
		return Mathf.Clamp(currentAngle + Mathf.DeltaAngle(currentAngle, target), 0f, downAngle);
	}

	private void SetAngle(float angle)
	{
		currentAngle = angle;
		pivot.localRotation = baseLocalRotation * Quaternion.AngleAxis(angle, Vector3.right);
	}

	public override void OnHover(InteractionPoint pointHovered, GameObject hoveringHand)
	{
	}

	public override void OnGrab(InteractionPoint pointGrabbed, GameObject grabbingHand)
	{
		if (!(state == null) && !isHeld)
		{
			bool flag = grabbingHand == EquipmentInteractor.instance.leftHand;
			if (state.NotifyGrabbed(flag))
			{
				isHeld = true;
				isHeldLeftHand = flag;
				EquipmentInteractor.instance.UpdateHandEquipment(this, flag);
				onGrab?.Invoke();
			}
		}
	}

	public override bool OnRelease(DropZone zoneReleased, GameObject releasingHand)
	{
		if (!base.OnRelease(zoneReleased, releasingHand))
		{
			return false;
		}
		ReleaseFromHand();
		return true;
	}

	public override void DropItemCleanup()
	{
		if (isHeld)
		{
			isHeld = false;
			if (state != null)
			{
				state.NotifyReleased();
			}
			onRelease?.Invoke();
		}
	}

	private void ReleaseFromHand()
	{
		EquipmentInteractor instance = EquipmentInteractor.instance;
		if ((isHeldLeftHand ? instance.leftHandHeldEquipment : instance.rightHandHeldEquipment) == this)
		{
			instance.UpdateHandEquipment(null, isHeldLeftHand);
		}
		DropItemCleanup();
	}

	private void ForceDropLocal()
	{
		isHeld = false;
		EquipmentInteractor.instance.ForceDropEquipment(this);
		onRelease?.Invoke();
	}

	private void PullDown()
	{
		bool flag = isHeldLeftHand;
		isHeld = false;
		EquipmentInteractor.instance.ForceDropEquipment(this);
		SetAngle(downAngle);
		state.NotifyPulledDown();
		onRelease?.Invoke();
		onPulledDownLocally?.Invoke();
		GorillaTagger.Instance.DoVibration(flag ? XRNode.LeftHand : XRNode.RightHand, snapHapticStrength, snapHapticDuration);
	}

	private void OnDownChanged(bool down)
	{
		if (down)
		{
			if (isHeld)
			{
				ForceDropLocal();
			}
			onSwitchedDown?.Invoke();
		}
		else
		{
			onSwitchedUp?.Invoke();
		}
	}

	public void ResetSwitch()
	{
		if (state != null)
		{
			state.RequestReset();
		}
	}

	public void NotifyPullSuccess()
	{
		if (state != null)
		{
			state.NotifyPullResult(success: true);
		}
	}

	public void NotifyPullFailure()
	{
		if (state != null)
		{
			state.NotifyPullResult(success: false);
		}
	}

	private void OnPullResult(bool success)
	{
		if (success)
		{
			onPullSuccess?.Invoke();
		}
		else
		{
			onPullFailure?.Invoke();
		}
	}

	private void OnDrawGizmosSelected()
	{
		Transform transform = ((pivot != null) ? pivot : base.transform);
		Quaternion q = (Application.isPlaying ? baseLocalRotation : transform.localRotation);
		Gizmos.matrix = ((transform.parent != null) ? transform.parent.localToWorldMatrix : Matrix4x4.identity) * Matrix4x4.TRS(transform.localPosition, q, transform.localScale);
		Vector3 vector = new Vector3(handleAxisOffset, handleMinRadius, 0f);
		Vector3 vector2 = new Vector3(handleAxisOffset, handleMaxRadius, 0f);
		Vector3 vector3 = vector2;
		Gizmos.color = Color.green;
		for (int i = 1; i <= 24; i++)
		{
			Vector3 vector4 = Quaternion.AngleAxis(downAngle * (float)i / 24f, Vector3.right) * vector2;
			Gizmos.DrawLine(vector3, vector4);
			vector3 = vector4;
		}
		Gizmos.color = Color.cyan;
		Gizmos.DrawLine(vector, vector2);
		Gizmos.color = Color.yellow;
		Quaternion quaternion = Quaternion.AngleAxis(downAngle - snapDownThreshold, Vector3.right);
		Gizmos.DrawLine(quaternion * vector, quaternion * vector2);
	}
}
