//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using BridgeSystem.Data;
using BridgeSystem.Interaction;
using BridgeSystem.Utils;
using BridgeSystem.UI;
namespace BridgeSystem.Core
{
	/// <summary>
	/// MonoBehaviour that manages bridge placement using a Finite State Machine.
	/// </summary>
	public sealed class BridgeManager : MonoBehaviour
	{
		public static BridgeManager Instance { get; private set; }

		[Header("Settings")]
		[SerializeField] private BridgeConfig _config;
		[SerializeField] private BridgeInputManager _inputManager;
		[SerializeField] private BridgeInstance _previewContainer;
		[SerializeField] private InventoryIcon _inventoryIcon;
		[SerializeField] private bool _showDebugInfo = true;

		private IPlacementState _currentState;
		private BridgeInstance _activeBridge;
		private Vector3 _startPoint;
		private readonly System.Collections.Generic.List<BridgeInstance> _gpuBridges = new System.Collections.Generic.List<BridgeInstance>();
		private BridgeSegment[] _combinedData = new BridgeSegment[10000];
		private BridgeComputeHelper _computeHelper;
		private bool _bufferNeedsUpload;
		private int _lastTotalCount;

		private static bool _enablePerformanceLogging = false;
		private static int _totalUpdateCalls = 0;
		private static int _repacksSkipped = 0;
		private static int _repacksPerformed = 0;
		private static long _repackTimeTicks = 0;
		private static long _renderTimeTicks = 0;

		public BridgeConfig Config => _config;
		public BridgeInstance ActiveBridge => _activeBridge;
		public BridgeInstance PreviewContainer => _previewContainer;
		public BridgeInputManager InputManager => _inputManager;
		public Vector3 StartPoint => _startPoint;

		#region Unity Lifecycle
		private void Awake()
		{
			if(Instance != null && Instance != this)
			{
				Destroy(Instance);
			}
			Instance = this;
		}

		private void Start()
		{
			RegisterInputListeners();

			_computeHelper = new BridgeComputeHelper();
			_computeHelper.Initialize();

			if (_previewContainer != null)
			{
				_previewContainer.Initialize(_config, true);
				_previewContainer.SetActive(false);
			}

			ChangeState(new IdleState(this));
		}

		private void OnDestroy()
		{
			UnregisterInputListeners();
			_computeHelper?.Release();
		}

		private void OnDrawGizmos()
		{
			_currentState?.OnDrawGizmos();
		}

		private void Update()
		{
			if (_gpuBridges.Count == 0 && _activeBridge == null) return;
			if (_computeHelper == null) return;

			if (_enablePerformanceLogging)
			{
				_totalUpdateCalls++;
			}

			bool isEditing = _activeBridge != null && _activeBridge.gameObject.activeInHierarchy && 
				_activeBridge.GetUseGPURendering() && _activeBridge.IsDirty;
			bool hasDirtyPlacedBridge = false;

			if (!isEditing && !_bufferNeedsUpload)
			{
				foreach (var bridge in _gpuBridges)
				{
					if (bridge == null || bridge == _activeBridge) continue;
					if (!bridge.GetUseGPURendering()) continue;
					if (bridge.IsDirty)
					{
						hasDirtyPlacedBridge = true;
						break;
					}
				}
			}

			if (_bufferNeedsUpload || isEditing || hasDirtyPlacedBridge)
			{
				if (_showDebugInfo)
				{
					string reason = _bufferNeedsUpload ? "buffer needs upload" : (isEditing ? "active bridge editing" : "dirty placed bridge");
					Debug.Log($"//-- [BridgeManager] REPACK: {reason}");
				}

				System.Diagnostics.Stopwatch sw = _enablePerformanceLogging ? System.Diagnostics.Stopwatch.StartNew() : null;
				RepackAndUpload();
				_bufferNeedsUpload = false;
				if (_enablePerformanceLogging && sw != null)
				{
					sw.Stop();
					_repackTimeTicks += sw.ElapsedTicks;
					_repacksPerformed++;
				}
			}
			else
			{
				if (_showDebugInfo)
				{
					Debug.Log("//-- [BridgeManager] REPACK: SKIPPED (no changes)");
				}

				if (_enablePerformanceLogging)
				{
					_repacksSkipped++;
				}
			}

			if (_lastTotalCount > 0)
			{
				System.Diagnostics.Stopwatch sw = _enablePerformanceLogging ? System.Diagnostics.Stopwatch.StartNew() : null;
				RenderAllMeshTypes(_lastTotalCount);
				if (_enablePerformanceLogging && sw != null)
				{
					sw.Stop();
					_renderTimeTicks += sw.ElapsedTicks;
				}
			}
		}
		#endregion

		#region Private API
		private void RepackAndUpload()
		{
			int totalCount = 0;

			foreach (var bridge in _gpuBridges)
			{
				if (bridge == null || bridge == _activeBridge) continue;
				if (!bridge.GetUseGPURendering()) continue;
				totalCount = PackBridgeData(bridge, totalCount);
				if (bridge.IsDirty)
				{
					bridge.ClearDirtyFlag();
				}
			}

			if (_activeBridge != null && _activeBridge.gameObject.activeInHierarchy && _activeBridge.GetUseGPURendering())
			{
				totalCount = PackBridgeData(_activeBridge, totalCount);
				if (_activeBridge.IsDirty)
				{
					_activeBridge.ClearDirtyFlag();
				}
			}

			_lastTotalCount = totalCount;
			if (totalCount > 0)
			{
				_computeHelper.UploadData(_combinedData, totalCount);
			}
		}

		private int PackBridgeData(BridgeInstance bridge, int startIndex)
		{
			var rawData = bridge.GetRawSegmentData();
			int count = bridge.SegmentCount;
			Matrix4x4 matrix = bridge.transform.localToWorldMatrix;

			for (int i = 0; i < count; i++)
			{
				if (startIndex >= _combinedData.Length) break;

				BridgeSegment seg = rawData[i];
				seg.bridgeMatrix = matrix;
				_combinedData[startIndex] = seg;
				startIndex++;
			}
			return startIndex;
		}

		private void RenderAllMeshTypes(int totalCount)
		{
			if (_config.StartMesh != null)
			{
				_computeHelper.RenderAll(_config.StartMesh, _config.GPUMaterial, 0, totalCount);
			}
			if (_config.MidMesh != null)
			{
				_computeHelper.RenderAll(_config.MidMesh, _config.GPUMaterial, 1, totalCount);
			}
			if (_config.FillerMesh != null)
			{
				_computeHelper.RenderAll(_config.FillerMesh, _config.GPUMaterial, 2, totalCount);
			}
			if (_config.EndMesh != null)
			{
				_computeHelper.RenderAll(_config.EndMesh, _config.GPUMaterial, 3, totalCount);
			}
		}
		private void RegisterInputListeners()
		{
			if (_inputManager != null)
			{
				_inputManager.OnSelectBridgeToggle += ToggleBridgeSelection;
				_inputManager.OnCancel += HandleCancel;
				_inputManager.OnPointerMoved += HandlePointerMoved;
				_inputManager.OnPlacementClick += HandlePlacementClick;
			}

			if (_inventoryIcon != null)
			{
				_inventoryIcon.OnClicked += ToggleBridgeSelection;
			}
		}

		private void UnregisterInputListeners()
		{
			if (_inputManager != null)
			{
				_inputManager.OnSelectBridgeToggle -= ToggleBridgeSelection;
				_inputManager.OnCancel -= HandleCancel;
				_inputManager.OnPointerMoved -= HandlePointerMoved;
				_inputManager.OnPlacementClick -= HandlePlacementClick;
			}

			if (_inventoryIcon != null)
			{
				_inventoryIcon.OnClicked -= ToggleBridgeSelection;
			}
		}

		private void HandleCancel() => _currentState?.HandleCancel();
		
		private void HandlePointerMoved(Vector2 screenPos) => _currentState?.HandlePointerMove(screenPos);
		
		private void HandlePlacementClick(Vector3 pos) => _currentState?.HandlePlacementClick(pos);

		private void ResetActiveBridge()
		{
			if (_activeBridge != null)
			{
				//-- Only reset and hide if it's the dedicated UI preview container
				if (_activeBridge == _previewContainer)
				{
					_activeBridge.ResetBridge();
					_activeBridge.SetActive(false);
				}
				_activeBridge = null;
			}
		}
		#endregion

		#region Public API
		public void ChangeState(IPlacementState newState)
		{
			if (_currentState != null)
			{
				_currentState.Exit();
				
				//-- If moving to Idle, ensure any active placement is cleaned up
				//-- This handles the case where states are changed directly without CancelPlacement()
				if (newState is IdleState)
				{
					ResetActiveBridge();
				}
			}

			_currentState = newState;
			_currentState.Enter();
			if(_showDebugInfo) Debug.Log($"//-- [FSM] Changed to state: {_currentState.GetType().Name}");
		}

		public void SetActiveBridge(BridgeInstance bridge) => _activeBridge = bridge;

		public void ToggleBridgeSelection()
		{
			if (_currentState is IdleState)
			{
				ChangeState(new SelectingState(this));
			}
			else
			{
				CancelPlacement();
			}
		}

		public void SetStartPoint(Vector3 point)
		{
			_startPoint = point;
			//-- When starting a fresh placement, we are moving the end point (Point B)
			//-- We need to re-instantiate PlacingState with this knowledge if we are already in it,
			//-- but typically this is called from SelectingState which then switches to PlacingState.
		}

		public void ChangeToPlacingState()
		{
			//-- Default for new placement: moving Point B, no offset
			ChangeState(new PlacingState(this, false, Vector3.zero));
		}

		public void FinalizeBridge(Vector3 end)
		{
			if (_activeBridge == null) return;

			//-- Handle Finalizing an Edit
			if (_activeBridge != _previewContainer)
			{
				_activeBridge.SetPreviewMode(false);
				_activeBridge = null; //-- Clear before state change to prevent ResetActiveBridge from hiding it
				_bufferNeedsUpload = true;
				ChangeState(new IdleState(this));
				return;
			}

			_activeBridge.CloneToPermanent(_startPoint, end);
			
			//-- Cleanup the active (preview) bridge
			ResetActiveBridge();
		}

		public void StartEdit(BridgeInstance bridge, bool movingStartPoint, Vector3 offset = default)
		{
			if (bridge == null) return;

			SetActiveBridge(bridge);
			bridge.StoreState();
			bridge.SetPreviewMode(true);

			//-- If we are moving the start point, the end point becomes our "anchor" (StartPoint in FSM logic)
			_startPoint = movingStartPoint ? bridge.PointB : bridge.PointA;
			
			ChangeState(new PlacingState(this, movingStartPoint, offset));
		}

		public void CancelPlacement()
		{
			if (_activeBridge != null && _activeBridge != _previewContainer)
			{
				_activeBridge.RestoreState();
				_activeBridge.SetPreviewMode(false);
				_bufferNeedsUpload = true;
			}

			ResetActiveBridge();
			ChangeState(new IdleState(this));
		}

		public void RegisterGPUBridge(BridgeInstance bridge)
		{
			if (bridge == null) return;
			if (!_gpuBridges.Contains(bridge))
			{
				_gpuBridges.Add(bridge);
				_bufferNeedsUpload = true;
			}
		}

		public void UnregisterGPUBridge(BridgeInstance bridge)
		{
			if (_gpuBridges.Remove(bridge))
			{
				_bufferNeedsUpload = true;
			}
		}

		public static void EnablePerformanceLogging(bool enable)
		{
			_enablePerformanceLogging = enable;
			if (enable)
			{
				ResetPerformanceStats();
				UnityEngine.Debug.Log("//-- [BridgeManager] Performance logging ENABLED");
			}
			else
			{
				UnityEngine.Debug.Log("//-- [BridgeManager] Performance logging DISABLED");
			}
		}

		public static void AppendPerformanceSummary(System.Text.StringBuilder sb)
		{
			if (_totalUpdateCalls == 0) return;

			sb.AppendLine($"//-- === GPU RENDERING ===");
			sb.AppendLine($"//-- Total Update() Calls: {_totalUpdateCalls}");
			
			if (_repacksPerformed > 0)
			{
				double avgRepackTimeTicks = (double)_repackTimeTicks / _repacksPerformed;
				double avgRepackTimeMs = avgRepackTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				sb.AppendLine($"//-- Repacks Performed: {_repacksPerformed} | Avg: {avgRepackTimeTicks:F1} ticks ({avgRepackTimeMs:F3}ms) | Total: {_repackTimeTicks} ticks");
			}
			
			sb.AppendLine($"//-- Repacks Skipped: {_repacksSkipped}");
			
			float skipRate = _totalUpdateCalls > 0 ? (_repacksSkipped / (float)_totalUpdateCalls * 100f) : 0f;
			sb.AppendLine($"//-- Skip Rate: {skipRate:F1}% (CPU cycles saved by dirty flag optimization)");
			
			if (_repacksPerformed > 0 && _repacksSkipped > 0)
			{
				double avgRepackTimeTicks = (double)_repackTimeTicks / _repacksPerformed;
				double avgRepackTimeMs = avgRepackTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				long estimatedTimeSavedTicks = (long)(_repacksSkipped * avgRepackTimeTicks);
				double estimatedTimeSavedMs = estimatedTimeSavedTicks / (double)System.Diagnostics.Stopwatch.Frequency * 1000.0;
				sb.AppendLine($"//-- Estimated Time Saved: ~{estimatedTimeSavedTicks} ticks (~{estimatedTimeSavedMs:F3}ms) (assuming skipped repacks would take avg time)");
			}

			if (_renderTimeTicks > 0)
			{
				double avgRenderTimeTicks = (double)_renderTimeTicks / _totalUpdateCalls;
				double avgRenderTimeMs = avgRenderTimeTicks / System.Diagnostics.Stopwatch.Frequency * 1000.0;
				double totalRenderTimeMs = _renderTimeTicks / (double)System.Diagnostics.Stopwatch.Frequency * 1000.0;
				sb.AppendLine($"//-- Rendering: Avg: {avgRenderTimeTicks:F1} ticks ({avgRenderTimeMs:F3}ms) per frame | Total: {_renderTimeTicks} ticks ({totalRenderTimeMs:F3}ms)");
			}
		}

		public static void ResetPerformanceStats()
		{
			_totalUpdateCalls = 0;
			_repacksSkipped = 0;
			_repacksPerformed = 0;
			_repackTimeTicks = 0;
			_renderTimeTicks = 0;
			UnityEngine.Debug.Log("//-- [BridgeManager] Performance stats reset");
		}
		#endregion
	}
}