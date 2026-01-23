//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using UnityEngine.InputSystem;
using BridgeSystem.Core;
namespace BridgeSystem.Utils
{
	/// <summary>
	/// Helper component to test and monitor BridgeInstance performance.
	/// Attach to any GameObject in the scene to enable performance logging.
	/// </summary>
	public class BridgePerformanceTester : MonoBehaviour
	{
		[Header("Performance Testing")]
		[SerializeField] private bool _enableOnStart = false;
		[SerializeField] private bool _verboseLogging = false;
		[SerializeField] private Key _toggleKey = Key.P;
		[SerializeField] private Key _summaryKey = Key.O;
		[SerializeField] private Key _resetKey = Key.R;
		[SerializeField] private Key _verboseToggleKey = Key.V;
		[SerializeField] private Key _toggleGPUModeKey = Key.G;
		[SerializeField] private BridgeManager _bridgeManager;

		private void Start()
		{
			if (_enableOnStart)
			{
				BridgeInstance.EnablePerformanceLogging(true, _verboseLogging);
				BridgeManager.EnablePerformanceLogging(true);
			}
		}

		private void Update()
		{
			Keyboard keyboard = Keyboard.current;
			if (keyboard == null) return;

			var toggleKeyControl = keyboard[_toggleKey];
			var summaryKeyControl = keyboard[_summaryKey];
			var resetKeyControl = keyboard[_resetKey];
			var verboseKeyControl = keyboard[_verboseToggleKey];
			var gpuToggleKeyControl = keyboard[_toggleGPUModeKey];

			if (toggleKeyControl != null && toggleKeyControl.wasPressedThisFrame)
			{
				bool currentState = BridgeInstance.IsPerformanceLoggingEnabled();
				BridgeInstance.EnablePerformanceLogging(!currentState, _verboseLogging);
				BridgeManager.EnablePerformanceLogging(!currentState);
			}

			if (verboseKeyControl != null && verboseKeyControl.wasPressedThisFrame)
			{
				_verboseLogging = !_verboseLogging;
				if (BridgeInstance.IsPerformanceLoggingEnabled())
				{
					BridgeInstance.EnablePerformanceLogging(true, _verboseLogging);
				}
				UnityEngine.Debug.Log($"//-- [BridgePerformanceTester] Verbose logging: {_verboseLogging}");
			}

			if (summaryKeyControl != null && summaryKeyControl.wasPressedThisFrame)
			{
				BridgeInstance.LogPerformanceSummary();
			}

			if (resetKeyControl != null && resetKeyControl.wasPressedThisFrame)
			{
				BridgeInstance.ResetPerformanceStats();
				BridgeManager.ResetPerformanceStats();
			}

			if (gpuToggleKeyControl != null && gpuToggleKeyControl.wasPressedThisFrame)
			{
				ToggleGPUModeOnAllBridges();
			}
		}

		private void ToggleGPUModeOnAllBridges()
		{
			bool newState = false;

			if (_bridgeManager != null && _bridgeManager.PreviewContainer != null)
			{
				var preview = _bridgeManager.PreviewContainer;
				if (preview != null)
				{
					newState = !preview.GetUseGPURendering();
					preview.SetUseGPURendering(newState);
					string mode = newState ? "GPU" : "CPU";
					UnityEngine.Debug.Log($"//-- [BridgePerformanceTester] Toggled all bridges to {mode} mode");
				}
			}
		}
	}
}