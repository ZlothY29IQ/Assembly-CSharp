using System;
using UnityEngine;

public abstract class SIGadgetGrenade : SIGadget
{
	public Action GrenadeFinished;

	public Renderer grenadeRenderer;

	[SerializeField]
	protected ThrownGadget thrownGadget;

	protected Rigidbody rb;

	protected GameEntity parentEntity;

	private Material _respawnMaterial;

	public void SetRespawnAmount(float amount)
	{
		if (!(grenadeRenderer == null))
		{
			if (_respawnMaterial == null)
			{
				_respawnMaterial = grenadeRenderer.material;
			}
			_respawnMaterial.SetFloat(ShaderProps._RespawnAmount, amount);
		}
	}

	protected virtual void OnDestroy()
	{
		if (_respawnMaterial != null)
		{
			UnityEngine.Object.Destroy(_respawnMaterial);
			_respawnMaterial = null;
		}
	}

	protected override void OnEnable()
	{
		base.OnEnable();
		rb = GetComponent<Rigidbody>();
		activatedLocally = false;
		thrownGadget.OnActivated += HandleActivated;
		thrownGadget.OnThrown += HandleThrown;
		thrownGadget.OnHitSurface += HandleHitSurface;
	}

	protected override void OnDisable()
	{
		thrownGadget.OnActivated -= HandleActivated;
		thrownGadget.OnThrown -= HandleThrown;
		thrownGadget.OnHitSurface -= HandleHitSurface;
		base.OnDisable();
	}

	protected abstract void HandleActivated();

	protected abstract void HandleThrown();

	protected abstract void HandleHitSurface();

	public override void OnEntityInit()
	{
		base.OnEntityInit();
		GameEntityId entityIdFromNetId = gameEntity.manager.GetEntityIdFromNetId((int)gameEntity.createData);
		parentEntity = gameEntity.manager.GetGameEntity(entityIdFromNetId);
		SIGadgetHolsterDisk component = parentEntity.GetComponent<SIGadgetHolsterDisk>();
		if (component != null)
		{
			component.RegisterGadget(this);
		}
	}
}
