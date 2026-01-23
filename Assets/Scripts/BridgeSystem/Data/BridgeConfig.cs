//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using BridgeSystem.Core;
namespace BridgeSystem.Data
{
	[CreateAssetMenu(fileName = "BridgeConfig", menuName = "Bridge System/Bridge Config")]
	public class BridgeConfig : ScriptableObject
	{
		[System.Serializable]
		public struct PartDimensions
		{
			public float length;
			public float pivotOffset;
		}


		[Header("Prefabs")]
		[SerializeField] private GameObject _startPrefab;
		[SerializeField] private GameObject _middlePrefab;
		[SerializeField] private GameObject _fillerPrefab;
		[SerializeField] private GameObject _endPrefab;

		[Header("Preview Prefabs")]
		[SerializeField] private GameObject _startPreviewPrefab;
		[SerializeField] private GameObject _middlePreviewPrefab;
		[SerializeField] private GameObject _fillerPreviewPrefab;
		[SerializeField] private GameObject _endPreviewPrefab;

		[Header("Bridge Settings")]
		[SerializeField, Range(0.1f, 1.0f)] private float _collisionRadiusMultiplier = 0.45f;
		[SerializeField] private float _verticalOffset = 0.5f;
		[SerializeField] private float _baseHeight = 0.0f;
		[SerializeField] private int _fillerPairSize = 2;

		[Header("GPU Rendering")]
		[SerializeField] private Mesh _startMesh;
		[SerializeField] private Mesh _midMesh;
		[SerializeField] private Mesh _fillerMesh;
		[SerializeField] private Mesh _endMesh;
		[SerializeField] private Material _gpuMaterial;
		[SerializeField] private Color _gpuColor = Color.white;
		[SerializeField] private int _maxSegments = 64;
		[SerializeField] private float _bridgeCenterY;
		[SerializeField] private float _bridgeSizeY;

		[Header("Baked Dimensions (Read-only)")]
		[SerializeField] private PartDimensions _startDims;
		[SerializeField] private PartDimensions _middleDims;
		[SerializeField] private PartDimensions _fillerDims;
		[SerializeField] private PartDimensions _endDims;
		[SerializeField] private float _bridgeWidth;

		public GameObject StartPrefab => _startPrefab;
		public GameObject MiddlePrefab => _middlePrefab;
		public GameObject FillerPrefab => _fillerPrefab;
		public GameObject EndPrefab => _endPrefab;

		public GameObject StartPreviewPrefab => _startPreviewPrefab;
		public GameObject MiddlePreviewPrefab => _middlePreviewPrefab;
		public GameObject FillerPreviewPrefab => _fillerPreviewPrefab;
		public GameObject EndPreviewPrefab => _endPreviewPrefab;

		public PartDimensions StartDims => _startDims;
		public PartDimensions MiddleDims => _middleDims;
		public PartDimensions FillerDims => _fillerDims;
		public PartDimensions EndDims => _endDims;
		public float BridgeWidth => _bridgeWidth;
		public float BridgeCenterY => _bridgeCenterY;
		public float BridgeSizeY => _bridgeSizeY;
		public float CollisionRadiusMultiplier => _collisionRadiusMultiplier;
		public float VerticalOffset => _verticalOffset;
		public float BaseHeight => _baseHeight;
		public int FillerPairSize => _fillerPairSize;

		public Mesh StartMesh => _startMesh;
		public Mesh MidMesh => _midMesh;
		public Mesh FillerMesh => _fillerMesh;
		public Mesh EndMesh => _endMesh;
		public Material GPUMaterial => _gpuMaterial;
		public Color GPUColor => _gpuColor;
		public int MaxSegments => _maxSegments;

		public PartDimensions GetDimensions(BridgePartType type)
		{
			return type switch
			{
				BridgePartType.Start or BridgePartType.StartPreview => _startDims,
				BridgePartType.Middle or BridgePartType.MiddlePreview => _middleDims,
				BridgePartType.Filler or BridgePartType.FillerPreview => _fillerDims,
				BridgePartType.End or BridgePartType.EndPreview => _endDims,
				_ => default
			};
		}

		public BridgePartType GetPreviewType(BridgePartType type)
		{
			return type switch
			{
				BridgePartType.Start => BridgePartType.StartPreview,
				BridgePartType.Middle => BridgePartType.MiddlePreview,
				BridgePartType.Filler => BridgePartType.FillerPreview,
				BridgePartType.End => BridgePartType.EndPreview,
				_ => type
			};
		}

#if UNITY_EDITOR
		[ContextMenu("Bake Dimensions")]
		public void BakeDimensions()
		{
			_startDims = CalculateDimensions(_startPrefab, out float startW);
			_middleDims = CalculateDimensions(_middlePrefab, out float midW);
			_fillerDims = CalculateDimensions(_fillerPrefab, out float fillW);
			_endDims = CalculateDimensions(_endPrefab, out float endW);

			//-- Bridge width is usually consistent, but we'll take the max found
			_bridgeWidth = Mathf.Max(startW, midW, fillW, endW);

			//-- Capture Y center and size from start piece
			if (_startPrefab != null)
			{
				GameObject temp = Instantiate(_startPrefab);
				temp.hideFlags = HideFlags.HideAndDontSave;

				if (!temp.TryGetComponent<BoxCollider>(out var box)) box = temp.AddComponent<BoxCollider>();

				float worldScaleY = temp.transform.lossyScale.y;
				_bridgeCenterY = box.center.y * worldScaleY;
				_bridgeSizeY = box.size.y * worldScaleY;

				DestroyImmediate(temp);
			}

			Debug.Log($"//-- [BridgeConfig] Dimensions Baked: Start={_startDims.length:F2}, Mid={_middleDims.length:F2}, Width={_bridgeWidth:F2}, CenterY={_bridgeCenterY:F2}, SizeY={_bridgeSizeY:F2}");

			UnityEditor.EditorUtility.SetDirty(this);
		}

		private PartDimensions CalculateDimensions(GameObject prefab, out float width)
		{
			width = 0f;
			if (prefab == null)
			{
				Debug.LogError("Prefab was null");
				return default;
			}

			GameObject temp = Instantiate(prefab);
			temp.hideFlags = HideFlags.HideAndDontSave;

			if (!temp.TryGetComponent<BoxCollider>(out var box)) box = temp.AddComponent<BoxCollider>();

			float worldScaleX = temp.transform.lossyScale.x;
			float worldScaleZ = temp.transform.lossyScale.z;
			
			float length = box.size.x * worldScaleX;
			width = box.size.z * worldScaleZ;

			float localStart = box.center.x - (box.size.x / 2f);
			float pivotOffset = -localStart * worldScaleX;

			PartDimensions dims = new PartDimensions { length = length, pivotOffset = pivotOffset };

			DestroyImmediate(temp);
			return dims;
		}
#endif
	}
}