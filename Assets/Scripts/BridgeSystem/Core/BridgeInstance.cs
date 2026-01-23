//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using System.Collections.Generic;
using System.Text;
using BridgeSystem.Data;
using BridgeSystem.Utils;
namespace BridgeSystem.Core
{
	public sealed class BridgeInstance : MonoBehaviour
	{
		private static bool _enablePerformanceLogging = false;
		private static bool _verboseLogging = false;
		private static int _totalUpdates = 0;
		private static int _totalSegmentsReused = 0;
		private static int _totalSegmentsReplaced = 0;
		private static int _totalSegmentsAdded = 0;
		private static int _totalSegmentsRemoved = 0;
		private static long _totalUpdateTimeTicks = 0;
		private static int _gpuModeUpdates = 0;
		private static int _gameObjectModeUpdates = 0;
		private static long _gpuModeTimeTicks = 0;
		private static long _gameObjectModeTimeTicks = 0;

		private BridgeConfig _config;
		private readonly List<GameObject> _activeSegments = new List<GameObject>();
		private readonly List<BridgePartType> _activeTypes = new List<BridgePartType>();
		private readonly List<BridgePartType> _requiredTypesCache = new List<BridgePartType>();

		private Vector3 _pointA;
		private Vector3 _pointB;
		private Vector3 _originalPointA;
		private Vector3 _originalPointB;
		private bool _isPreview;
		private bool _isObstructed;
		private bool _isDirty;

		private BridgeSegment[] _gpuSegmentData;

		[Header("GPU Rendering")]
		[SerializeField] private bool _useGPURendering = false;
		[SerializeField] private BoxCollider _mainVolumeCollider;

		public event System.Action OnExpanded;
		public event System.Action OnContracted;

		public Vector3 PointA => _pointA;
		public Vector3 PointB => _pointB;
		public bool IsPreview => _isPreview;
		public bool IsObstructed => _isObstructed;

		public bool IsValidPlacement => HasStartPiece && HasMiddlePiece && HasEndPiece && !_isObstructed;

		public bool HasStartPiece => _activeTypes.Contains(BridgePartType.Start) || _activeTypes.Contains(BridgePartType.StartPreview);
		
		public bool HasMiddlePiece => _activeTypes.Contains(BridgePartType.Middle) || _activeTypes.Contains(BridgePartType.MiddlePreview);
		
		public bool HasEndPiece => _activeTypes.Contains(BridgePartType.End) || _activeTypes.Contains(BridgePartType.EndPreview);

		public int SegmentCount => _requiredTypesCache.Count;

		public bool IsDirty => _isDirty;

		#region Unity Lifecycle
		private void OnEnable()
		{
			if (_useGPURendering && BridgeManager.Instance != null)
			{
				BridgeManager.Instance.RegisterGPUBridge(this);
			}
		}

		private void OnDisable()
		{
			if (BridgeManager.Instance != null)
			{
				BridgeManager.Instance.UnregisterGPUBridge(this);
			}
		}

		private void OnDestroy()
		{
			if (BridgeManager.Instance != null)
			{
				BridgeManager.Instance.UnregisterGPUBridge(this);
			}
		}
		#endregion

		#region Private API
		private void GetRequiredSequence(float totalDist, List<BridgePartType> sequence, bool anchorPointB)
		{
			sequence.Clear();
			var sDims = _config.StartDims;
			var mDims = _config.MiddleDims;
			var fDims = _config.FillerDims;
			var eDims = _config.EndDims;

			//-- If the distance is too short for even a Start and End piece combined
			if (totalDist < sDims.length + eDims.length)
			{
				//-- When editing from Start (anchorPointB=true), we need both Start and End pieces
				//-- to maintain a valid bridge structure, even if too short.
				//-- When placing new (anchorPointB=false), only Start piece is needed.
				if (anchorPointB)
				{
					sequence.Add(BridgePartType.Start);
					sequence.Add(BridgePartType.End);
				}
				else
				{
					sequence.Add(BridgePartType.Start);
				}
				return;
			}

			//-- Normal bridge sequence: Start, [Fillers], Middle, [Fillers], End
			sequence.Add(BridgePartType.Start);

			float bridgeGap = totalDist - (sDims.length + eDims.length);
			
			//-- Ensure we have room for at least one middle piece
			if (bridgeGap >= mDims.length)
			{
				int middleCount = Mathf.Max(1, Mathf.FloorToInt(bridgeGap / mDims.length));
				float remainingSpace = bridgeGap - (middleCount * mDims.length);
				int fillerCount = Mathf.FloorToInt(remainingSpace / (fDims.length * _config.FillerPairSize)) * _config.FillerPairSize;

				int halfFiller = fillerCount / 2; //--For symmetry
				for (int i = 0; i < halfFiller; i++) sequence.Add(BridgePartType.Filler);
				for (int i = 0; i < middleCount; i++) sequence.Add(BridgePartType.Middle);
				for (int i = 0; i < halfFiller; i++) sequence.Add(BridgePartType.Filler);
			}

			sequence.Add(BridgePartType.End);
		}

		private void ReturnSegmentToPool(int index)
		{
			if (index < 0 || index >= _activeSegments.Count) return;
		
			BridgePooler.Instance.ReturnToPool(_activeSegments[index], _activeTypes[index]);
		
			if (index == _activeSegments.Count - 1)
			{
				_activeSegments.RemoveAt(index);
				_activeTypes.RemoveAt(index);
			}
		}

		private void SpawnAndInsertSegment(BridgePartType type, int index)
		{
			GameObject segment = BridgePooler.Instance.Get(type);
			if (segment != null)
			{
				segment.transform.SetParent(transform, false);
				if (index < _activeSegments.Count)
				{
					_activeSegments[index] = segment;
					_activeTypes[index] = type;
				}
				else
				{
					_activeSegments.Add(segment);
					_activeTypes.Add(type);
				}
			}
		}

		private void ClearToPool()
		{
			if (BridgePooler.Instance == null) return;

			for (int i = 0; i < _activeSegments.Count; i++)
			{
				BridgePooler.Instance.ReturnToPool(_activeSegments[i], _activeTypes[i]);
			}
			_activeSegments.Clear();
			_activeTypes.Clear();
		}

		private int GetPartTypeInt(BridgePartType type)
		{
			return type switch
			{
				BridgePartType.Start or BridgePartType.StartPreview => 0,
				BridgePartType.Middle or BridgePartType.MiddlePreview => 1,
				BridgePartType.Filler or BridgePartType.FillerPreview => 2,
				BridgePartType.End or BridgePartType.EndPreview => 3,
				_ => -1
			};
		}

	private void UpdateGPUBuffer(bool anchorPointB, float actualTotalLength)
	{
		if (_config == null)
		{
			Debug.LogError("//-- [BridgeInstance] UpdateGPUBuffer called but _config is null!");
			return;
		}

		float cursor = anchorPointB ? -actualTotalLength : 0f;
		int segmentCount = _requiredTypesCache.Count;
		float alpha = _isPreview ? 0.5f : 1.0f;

		for (int i = 0; i < segmentCount; i++)
			{
				BridgePartType targetType = _requiredTypesCache[i];
				var dims = _config.GetDimensions(targetType);
				int partTypeInt = GetPartTypeInt(targetType);

				_gpuSegmentData[i] = new BridgeSegment
				{
					partType = partTypeInt,
					localPosition = cursor + dims.pivotOffset,
					length = dims.length,
					pivotOffset = dims.pivotOffset,
					bridgeMatrix = Matrix4x4.identity,
					alpha = alpha
				};

				cursor += dims.length;
			}
		}

		private void UpdateGPUCollider(float totalLength, bool anchorPointB)
		{
			if (_mainVolumeCollider == null) return;

			if (_useGPURendering && !_isPreview)
			{
				if (_config == null)
				{
					Debug.LogError("//-- [BridgeInstance] UpdateGPUCollider called but _config is null!");
					return;
				}

				_mainVolumeCollider.enabled = true;
				float centerX = anchorPointB ? -totalLength / 2f : totalLength / 2f;
				_mainVolumeCollider.center = new Vector3(centerX, _config.BridgeCenterY, 0);
				_mainVolumeCollider.size = new Vector3(totalLength, _config.BridgeSizeY, _config.BridgeWidth);
			}
			else
			{
				_mainVolumeCollider.enabled = false;
			}
		}
		#endregion

		#region Public API
		public void SetPreviewMode(bool isPreview)
		{
			_isPreview = isPreview;
			UpdateBridge(_pointA, _pointB);
		}

		public void StoreState()
		{
			_originalPointA = _pointA;
			_originalPointB = _pointB;
		}

		public void RestoreState()
		{
			UpdateBridge(_originalPointA, _originalPointB);
		}

		public void SetActive(bool isActive)
		{
			if (this == null)
			{
				Debug.LogError("//-- [BridgeInstance] SetActive called on a null or destroyed instance.");
				return;
			}
			if (gameObject == null)
			{
				Debug.LogError("//-- [BridgeInstance] SetActive called but gameObject is null.");
				return;
			}
			gameObject.SetActive(isActive);
		}

		public void SetObstructed(bool obstructed) => _isObstructed = obstructed;

		public void SetUseGPURendering(bool useGPURendering)
		{
			if (_useGPURendering == useGPURendering) return;
			
			_useGPURendering = useGPURendering;
			
			if (_useGPURendering && gameObject.activeInHierarchy && BridgeManager.Instance != null)
			{
				BridgeManager.Instance.RegisterGPUBridge(this);
			}
			else if (!_useGPURendering && BridgeManager.Instance != null)
			{
				BridgeManager.Instance.UnregisterGPUBridge(this);
			}
			
			if (_config != null && (_pointA != Vector3.zero || _pointB != Vector3.zero))
			{
				UpdateBridge(_pointA, _pointB);
			}
		}

		public bool GetUseGPURendering() => _useGPURendering;

		public Collider GetMainCollider() => _mainVolumeCollider;

		public void Initialize(BridgeConfig config, bool isPreview = false)
		{
			_config = config;
			_isPreview = isPreview;

			if (_config == null)
			{
				Debug.LogError("//-- [BridgeInstance] Initialize called with null config!");
				return;
			}

			if (_gpuSegmentData == null)
			{
				_gpuSegmentData = new BridgeSegment[_config.MaxSegments];
			}

			if (_useGPURendering && gameObject.activeInHierarchy && BridgeManager.Instance != null)
			{
				BridgeManager.Instance.RegisterGPUBridge(this);
			}
		}

		public void CloneToPermanent(Vector3 start, Vector3 end)
		{
			GameObject permanentObj = BridgePooler.Instance.Get(BridgePartType.BridgeContainer);
			if (permanentObj == null)
			{
				Debug.LogError("//-- [BridgeInstance] Could not fetch BridgeContainer from pooler!");
				return;
			}

			permanentObj.transform.SetParent(null);
#if UNITY_EDITOR
			permanentObj.name = "Bridge_" + Time.time;
#endif

			if (!permanentObj.TryGetComponent<BridgeInstance>(out var permanentBridge))
			{
				permanentBridge = permanentObj.AddComponent<BridgeInstance>();
			}

			Vector3 posBeforeInit = permanentObj.transform.position;
			permanentBridge.SetUseGPURendering(_useGPURendering);
			permanentBridge.Initialize(_config, false);
			permanentBridge.UpdateBridge(start, end);
		}

	public void ResetBridge()
	{
		ClearToPool();
		_pointA = Vector3.zero;
		_pointB = Vector3.zero;
		_requiredTypesCache.Clear();
		_isDirty = true;
		_isObstructed = false;
	}

		public BridgeSegment[] GetRawSegmentData()
		{
			return _gpuSegmentData;
		}

		public void ClearDirtyFlag() => _isDirty = false;

		public void UpdateBridge(Vector3 start, Vector3 end, bool anchorPointB = false)
		{
			if (_config == null) return;

			_isDirty = true;
			System.Diagnostics.Stopwatch sw = _enablePerformanceLogging ? System.Diagnostics.Stopwatch.StartNew() : null;
			int countBefore = _useGPURendering ? _activeTypes.Count : _activeSegments.Count;
			int segmentsReused = 0;
			int segmentsReplaced = 0;
			int segmentsAdded = 0;
			int segmentsRemoved = 0;

			float totalDist = Vector3.Distance(start, end);
			_pointA = start;
			_pointB = end;

			GetRequiredSequence(totalDist, _requiredTypesCache, anchorPointB);

			float actualTotalLength = 0f;
			for (int i = 0; i < _requiredTypesCache.Count; i++)
			{
				actualTotalLength += _config.GetDimensions(_requiredTypesCache[i]).length;
			}

			Vector3 dir = (_pointB - _pointA).normalized;
			Vector3 flatDir = dir != Vector3.zero ? new Vector3(dir.x, 0, dir.z).normalized : Vector3.right;
			Vector3 posBeforeSet = transform.position;
			Vector3 targetPos = anchorPointB ? _pointB : _pointA;
			Quaternion targetRot = Quaternion.LookRotation(flatDir == Vector3.zero ? Vector3.right : flatDir, Vector3.up) 
				* Quaternion.Euler(0, -90, 0);
						
			transform.SetPositionAndRotation(targetPos, targetRot);
			
			if (_useGPURendering)
			{
				UpdateGPUBuffer(anchorPointB, actualTotalLength);

				_activeTypes.Clear();
				for (int i = 0; i < _requiredTypesCache.Count; i++)
				{
					BridgePartType targetType = _requiredTypesCache[i];
					BridgePartType actualType = _isPreview ? _config.GetPreviewType(targetType) : targetType;
					_activeTypes.Add(actualType);
				}
			}
			else
			{
				while (_activeSegments.Count > _requiredTypesCache.Count)
				{
					ReturnSegmentToPool(_activeSegments.Count - 1);
					segmentsRemoved++;
				}
				float cursor = anchorPointB ? -actualTotalLength : 0f;
				for (int i = 0; i < _requiredTypesCache.Count; i++)
				{
					BridgePartType targetType = _requiredTypesCache[i];
					BridgePartType actualType = _isPreview ? _config.GetPreviewType(targetType) : targetType;

					if (i < _activeSegments.Count)
					{
						if (_activeTypes[i] != actualType)
						{
							ReturnSegmentToPool(i);
							SpawnAndInsertSegment(actualType, i);
							segmentsReplaced++;
						}
						else
						{
							segmentsReused++;
						}
					}
					else
					{
						SpawnAndInsertSegment(actualType, i);
						segmentsAdded++;
					}

					if (i < _activeSegments.Count && _activeSegments[i] != null)
					{
						var dims = _config.GetDimensions(targetType);
						_activeSegments[i].transform.localPosition = new Vector3(cursor + dims.pivotOffset, 0, 0);
						cursor += dims.length;
					}
				}
			}

			int countAfter = _useGPURendering ? _activeTypes.Count : _activeSegments.Count;
			if (countAfter > countBefore)
			{
				OnExpanded?.Invoke();
			}
			else if (countAfter < countBefore)
			{
				OnContracted?.Invoke();
			}

			UpdateGPUCollider(actualTotalLength, anchorPointB);

			if (_enablePerformanceLogging && sw != null)
			{
				sw.Stop();
				long elapsedTicks = sw.ElapsedTicks;
				_totalUpdates++;
				_totalUpdateTimeTicks += elapsedTicks;

				if (_useGPURendering)
				{
					_gpuModeUpdates++;
					_gpuModeTimeTicks += elapsedTicks;
				}
				else
				{
					_gameObjectModeUpdates++;
					_gameObjectModeTimeTicks += elapsedTicks;
					_totalSegmentsReused += segmentsReused;
					_totalSegmentsReplaced += segmentsReplaced;
					_totalSegmentsAdded += segmentsAdded;
					_totalSegmentsRemoved += segmentsRemoved;
				}

				if (_verboseLogging)
				{
					string mode = _useGPURendering ? "GPU" : "GameObject";
					double elapsedMs = elapsedTicks / (double)System.Diagnostics.Stopwatch.Frequency * 1000.0;
					string logMsg = $"//-- [BridgeInstance] Update #{_totalUpdates} ({mode}) | " +
						$"Time: {elapsedTicks} ticks ({elapsedMs:F3}ms) | " +
						$"Total Segments: {countAfter}";
					
					if (!_useGPURendering)
					{
						logMsg += $" | Reused: {segmentsReused} (saved {segmentsReused * 2} pool ops) | " +
							$"Replaced: {segmentsReplaced} | " +
							$"Added: {segmentsAdded} | " +
							$"Removed: {segmentsRemoved}";
					}
					
					UnityEngine.Debug.Log(logMsg);
				}
			}
		}

		#region Debug
		public static bool IsPerformanceLoggingEnabled() => _enablePerformanceLogging;

		public static void EnablePerformanceLogging(bool enable, bool verbose = false)
		{
			_enablePerformanceLogging = enable;
			_verboseLogging = verbose;
			if (enable)
			{
				ResetPerformanceStats();
				UnityEngine.Debug.Log($"//-- [BridgeInstance] Performance logging ENABLED (Verbose: {verbose})");
			}
			else
			{
				UnityEngine.Debug.Log("//-- [BridgeInstance] Performance logging DISABLED");
			}
		}

		public static void LogPerformanceSummary()
		{
			if (_totalUpdates == 0)
			{
				UnityEngine.Debug.LogWarning("//-- [BridgeInstance] No performance data collected. Enable logging first.");
				return;
			}

			double avgTimeTicks = (double)_totalUpdateTimeTicks / _totalUpdates;
			double avgTimeMs = avgTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("//-- [BridgeInstance] === PERFORMANCE SUMMARY ===");
			sb.AppendLine($"//-- Total Updates: {_totalUpdates}");
			sb.AppendLine($"//-- Overall Average Update Time: {avgTimeTicks:F1} ticks ({avgTimeMs:F3}ms)");

			if (_gpuModeUpdates > 0)
			{
				double gpuAvgTimeTicks = (double)_gpuModeTimeTicks / _gpuModeUpdates;
				double gpuAvgTimeMs = gpuAvgTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				double gpuTotalTimeMs = _gpuModeTimeTicks / (double)System.Diagnostics.Stopwatch.Frequency * 1000.0;
				sb.AppendLine($"//-- GPU Mode: {_gpuModeUpdates} updates | Avg: {gpuAvgTimeTicks:F1} ticks ({gpuAvgTimeMs:F3}ms) | Total: {_gpuModeTimeTicks} ticks ({gpuTotalTimeMs:F3}ms)");
			}

			if (_gameObjectModeUpdates > 0)
			{
				double goAvgTimeTicks = (double)_gameObjectModeTimeTicks / _gameObjectModeUpdates;
				double goAvgTimeMs = goAvgTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				double goTotalTimeMs = _gameObjectModeTimeTicks / (double)System.Diagnostics.Stopwatch.Frequency * 1000.0;
				int totalPoolOpsAvoided = _totalSegmentsReused * 2;
				int totalSegmentOps = _totalSegmentsReused + _totalSegmentsReplaced + _totalSegmentsAdded;
				float reuseRate = totalSegmentOps > 0 ? (_totalSegmentsReused / (float)totalSegmentOps * 100f) : 0f;
				
				sb.AppendLine($"//-- GameObject Mode: {_gameObjectModeUpdates} updates | Avg: {goAvgTimeTicks:F1} ticks ({goAvgTimeMs:F3}ms) | Total: {_gameObjectModeTimeTicks} ticks ({goTotalTimeMs:F3}ms)");
				sb.AppendLine($"//-- Segments Reused: {_totalSegmentsReused} ({reuseRate:F1}% reuse rate)");
				sb.AppendLine($"//-- Segments Replaced: {_totalSegmentsReplaced}");
				sb.AppendLine($"//-- Segments Added: {_totalSegmentsAdded}");
				sb.AppendLine($"//-- Segments Removed: {_totalSegmentsRemoved}");
				sb.AppendLine($"//-- Pool Operations AVOIDED: {totalPoolOpsAvoided} (Return+Get)");
			}

			if (_gpuModeUpdates > 0 && _gameObjectModeUpdates > 0)
			{
				double gpuAvgTimeTicks = (double)_gpuModeTimeTicks / _gpuModeUpdates;
				double goAvgTimeTicks = (double)_gameObjectModeTimeTicks / _gameObjectModeUpdates;
				double gpuAvgTimeMs = gpuAvgTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				double goAvgTimeMs = goAvgTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				
				if (gpuAvgTimeTicks > 0.0)
				{
					double speedup = goAvgTimeMs / gpuAvgTimeMs;
					sb.AppendLine($"//-- === COMPARISON ===");
					sb.AppendLine($"//-- GPU Mode: {gpuAvgTimeTicks:F1} ticks ({gpuAvgTimeMs:F3}ms) avg ({_gpuModeUpdates} updates)");
					sb.AppendLine($"//-- GameObject Mode: {goAvgTimeTicks:F1} ticks ({goAvgTimeMs:F3}ms) avg ({_gameObjectModeUpdates} updates)");
					sb.AppendLine($"//-- GPU Speedup: {speedup:F2}x faster");
				}
				else
				{
					sb.AppendLine($"//-- === COMPARISON ===");
					sb.AppendLine($"//-- GPU Mode: {gpuAvgTimeTicks:F1} ticks ({gpuAvgTimeMs:F3}ms) avg ({_gpuModeUpdates} updates)");
					sb.AppendLine($"//-- GameObject Mode: {goAvgTimeTicks:F1} ticks ({goAvgTimeMs:F3}ms) avg ({_gameObjectModeUpdates} updates)");
					sb.AppendLine($"//-- Warning: GPU avg time is 0, cannot calculate speedup");
				}
			}
			else if (_gpuModeUpdates == 0 && _gameObjectModeUpdates > 0)
			{
				sb.AppendLine($"//-- === COMPARISON ===");
				sb.AppendLine($"//-- No GPU mode data collected. Toggle to GPU mode (G key) and test to compare.");
			}
			else if (_gpuModeUpdates > 0 && _gameObjectModeUpdates == 0)
			{
				sb.AppendLine($"//-- === COMPARISON ===");
				sb.AppendLine($"//-- No GameObject mode data collected. Toggle to GameObject mode (G key) and test to compare.");
			}

			BridgeManager.AppendPerformanceSummary(sb);

			UnityEngine.Debug.Log(sb.ToString());
		}

		public static void ResetPerformanceStats()
		{
			_totalUpdates = 0;
			_totalSegmentsReused = 0;
			_totalSegmentsReplaced = 0;
			_totalSegmentsAdded = 0;
			_totalSegmentsRemoved = 0;
			_totalUpdateTimeTicks = 0;
			_gpuModeUpdates = 0;
			_gameObjectModeUpdates = 0;
			_gpuModeTimeTicks = 0;
			_gameObjectModeTimeTicks = 0;
			UnityEngine.Debug.Log("//-- [BridgeInstance] Performance stats reset");
		}
		#endregion

		#endregion
	}
}