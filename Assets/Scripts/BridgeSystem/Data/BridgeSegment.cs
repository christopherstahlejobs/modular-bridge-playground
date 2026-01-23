//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
namespace BridgeSystem.Data
{
	public struct BridgeSegment
	{
		public int partType;
		public float localPosition;
		public float length;
		public float pivotOffset;
		public Matrix4x4 bridgeMatrix;
		public float alpha;
	}
}