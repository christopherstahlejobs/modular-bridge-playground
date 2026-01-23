//-- © 2026 Christopher Stahle. All rights reserved.
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using BridgeSystem.Data;
namespace BridgeSystem.Utils
{
	public class BridgeComputeHelper
	{
		public static BridgeComputeHelper Instance { get; private set; }

		private const int MAX_GLOBAL_SEGMENTS = 10000;

		private ComputeBuffer _globalSegmentBuffer;
		private GraphicsBuffer _argsBuffer;
		private GraphicsBuffer.IndirectDrawIndexedArgs[] _args = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
		private MaterialPropertyBlock _sharedPropBlock;

		public BridgeComputeHelper()
		{
			Instance = this;
		}

		public void Initialize()
		{
			if (_globalSegmentBuffer == null)
			{
				_globalSegmentBuffer = new ComputeBuffer(MAX_GLOBAL_SEGMENTS, Marshal.SizeOf<BridgeSegment>());
			}

			if (_argsBuffer == null)
			{
				_argsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
			}

			if (_sharedPropBlock == null)
			{
				_sharedPropBlock = new MaterialPropertyBlock();
			}
		}

		public void UploadData(BridgeSegment[] data, int count)
		{
			if (_globalSegmentBuffer == null || data == null || count <= 0) return;
			_globalSegmentBuffer.SetData(data, 0, 0, count);
		}

		public void RenderAll(Mesh mesh, Material mat, int partType, int totalSegments)
		{
			if (totalSegments <= 0 || mesh == null || mat == null) return;
			if (_argsBuffer == null || _globalSegmentBuffer == null) return;

			_args[0].indexCountPerInstance = (uint)mesh.GetIndexCount(0);
			_args[0].instanceCount = (uint)totalSegments;
			_args[0].startIndex = 0;
			_args[0].baseVertexIndex = 0;
			_args[0].startInstance = 0;
			_argsBuffer.SetData(_args);

			_sharedPropBlock.SetBuffer("OutputBuffer", _globalSegmentBuffer);
			_sharedPropBlock.SetInt("_TargetPartType", partType);

			RenderParams rp = new RenderParams(mat);
			rp.worldBounds = new Bounds(Vector3.zero, Vector3.one * 10000f);
			rp.matProps = _sharedPropBlock;
			rp.shadowCastingMode = ShadowCastingMode.On;
			rp.receiveShadows = true;
			Graphics.RenderMeshIndirect(rp, mesh, _argsBuffer, 1, 0);
		}

		public void Release()
		{
			_globalSegmentBuffer?.Release();
			_argsBuffer?.Release();
			_globalSegmentBuffer = null;
			_argsBuffer = null;
		}
	}
}