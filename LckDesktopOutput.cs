using System;
using Liv.Lck;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class LckDesktopOutput : ILckMonitor, IDisposable
{
	private class CopyPass : ScriptableRenderPass
	{
		private class PassData
		{
			public RTHandle Source;

			public Vector4 ScaleBias;
		}

		public RTHandle Source;

		public float VisibleWidth;

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			UniversalResourceData universalResourceData = frameData.Get<UniversalResourceData>();
			PassData passData;
			using IRasterRenderGraphBuilder rasterRenderGraphBuilder = renderGraph.AddRasterRenderPass<PassData>("LCK Desktop Output", out passData, "C:\\Users\\root\\GT\\Assets\\LCK Integration\\Scripts\\LckDesktopOutput.cs", 122);
			bool flag = universalResourceData.isActiveTargetBackBuffer && SystemInfo.graphicsUVStartsAtTop;
			passData.Source = Source;
			passData.ScaleBias = new Vector4(VisibleWidth, flag ? (-1f) : 1f, (1f - VisibleWidth) * 0.5f, flag ? 1f : 0f);
			rasterRenderGraphBuilder.SetRenderAttachment(universalResourceData.activeColorTexture, 0);
			rasterRenderGraphBuilder.SetRenderFunc((PassData data, RasterGraphContext context) =>
			{
				Blitter.BlitTexture(context.cmd, data.Source, data.ScaleBias, 0f, bilinear: true);
			});
		}
	}

	private readonly CopyPass _pass = new CopyPass
	{
		renderPassEvent = RenderPassEvent.AfterRendering
	};

	private Camera _camera;

	private RenderTexture _source;

	private RTHandle _sourceHandle;

	public string MonitorId => "LCK Desktop Output";

	public RenderTexture Source => _source;

	public void SetRenderTexture(RenderTexture renderTexture)
	{
		if (!(_source == renderTexture) || _sourceHandle == null)
		{
			_sourceHandle?.Release();
			_sourceHandle = ((renderTexture != null) ? RTHandles.Alloc(renderTexture) : null);
			_source = renderTexture;
		}
	}

	public void Show(Camera replacedCamera)
	{
		if (_camera == null)
		{
			CreateCamera();
		}
		_camera.depth = replacedCamera.depth;
		_camera.targetDisplay = replacedCamera.targetDisplay;
		if (!_camera.enabled)
		{
			_camera.enabled = true;
			RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
		}
	}

	public void Hide()
	{
		RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
		if (_camera != null)
		{
			_camera.enabled = false;
		}
	}

	public void Dispose()
	{
		Hide();
		SetRenderTexture(null);
		if (_camera != null)
		{
			UnityEngine.Object.Destroy(_camera.gameObject);
		}
	}

	private void CreateCamera()
	{
		_camera = new GameObject(MonitorId).AddComponent<Camera>();
		_camera.enabled = false;
		_camera.cullingMask = 0;
		_camera.clearFlags = CameraClearFlags.Color;
		_camera.backgroundColor = Color.black;
		_camera.stereoTargetEye = StereoTargetEyeMask.None;
		_camera.useOcclusionCulling = false;
		_camera.allowMSAA = false;
		_camera.allowHDR = false;
		UniversalAdditionalCameraData universalAdditionalCameraData = _camera.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.allowXRRendering = false;
		universalAdditionalCameraData.renderShadows = false;
		universalAdditionalCameraData.renderPostProcessing = false;
		universalAdditionalCameraData.requiresColorOption = CameraOverrideOption.Off;
		universalAdditionalCameraData.requiresDepthOption = CameraOverrideOption.Off;
	}

	private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
	{
		if (!(camera != _camera) && !(_source == null) && _sourceHandle != null)
		{
			float num = (float)camera.pixelWidth / (float)camera.pixelHeight;
			float num2 = (float)_source.width / (float)_source.height;
			_pass.Source = _sourceHandle;
			_pass.VisibleWidth = Mathf.Min(1f, num / num2);
			camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
		}
	}
}
