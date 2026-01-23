//-- © 2026 Christopher Stahle. All rights reserved.
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using BridgeSystem.Core;
using BridgeSystem.Data;

namespace BridgeSystem.Utils
{
	public class BridgeBenchmarkTester : MonoBehaviour
	{
		[Header("Benchmark Settings")]
		[SerializeField] private int _bridgeCount = 50;
		[SerializeField] private Key _runBenchmarkKey = Key.B;
		[SerializeField] private Key _clearBridgesKey = Key.C;
		[SerializeField] private bool _autoCleanup = true;

		private readonly List<BridgeInstance> _createdBridges = new List<BridgeInstance>();
		private bool _isRunningBenchmark = false;

		private void Update()
		{
			if (_isRunningBenchmark) return;

			Keyboard keyboard = Keyboard.current;
			if (keyboard == null) return;

			var benchmarkKeyControl = keyboard[_runBenchmarkKey];
			var clearKeyControl = keyboard[_clearBridgesKey];

			if (benchmarkKeyControl != null && benchmarkKeyControl.wasPressedThisFrame)
			{
				RunBenchmark();
			}

			if (clearKeyControl != null && clearKeyControl.wasPressedThisFrame)
			{
				ClearAllBridges();
			}
		}

		public void RunBenchmark()
		{
			if (_isRunningBenchmark)
			{
				UnityEngine.Debug.LogWarning("//-- [BridgeBenchmarkTester] Benchmark already running!");
				return;
			}

			if (BridgeManager.Instance == null)
			{
				UnityEngine.Debug.LogError("//-- [BridgeBenchmarkTester] BridgeManager.Instance is null!");
				return;
			}

			if (BridgeManager.Instance.Config == null)
			{
				UnityEngine.Debug.LogError("//-- [BridgeBenchmarkTester] BridgeConfig is null!");
				return;
			}

			if (BridgePooler.Instance == null)
			{
				UnityEngine.Debug.LogError("//-- [BridgeBenchmarkTester] BridgePooler.Instance is null!");
				return;
			}

			_isRunningBenchmark = true;
			UnityEngine.Debug.Log($"//-- [BridgeBenchmarkTester] Starting benchmark with {_bridgeCount} bridges...");

			ClearAllBridges();

			BridgeConfig config = BridgeManager.Instance.Config;
			Stopwatch totalSw = Stopwatch.StartNew();

			BenchmarkResult cpuResult = RunCPUBenchmark(config);
			ClearAllBridges();

			BenchmarkResult gpuResult = RunGPUBenchmark(config);
			
			totalSw.Stop();

			PrintBenchmarkResults(cpuResult, gpuResult, totalSw.ElapsedMilliseconds, config);

			if (_autoCleanup)
			{
				ClearAllBridges();
			}

			_isRunningBenchmark = false;
		}

		private float CalculateBridgeLength(BridgeConfig config)
		{
			return config.StartDims.length + 
			       config.FillerDims.length + 
			       config.MiddleDims.length + 
			       config.FillerDims.length + 
			       config.EndDims.length;
		}

		private BenchmarkResult RunCPUBenchmark(BridgeConfig config)
		{
			UnityEngine.Debug.Log("//-- [BridgeBenchmarkTester] Running CPU (GameObject) benchmark...");
			
			float bridgeLength = CalculateBridgeLength(config);
			
			Stopwatch sw = Stopwatch.StartNew();
			Stopwatch creationSw = new Stopwatch();
			Stopwatch initSw = new Stopwatch();
			Stopwatch updateSw = new Stopwatch();
			
			long creationTimeTicks = 0;
			long initializationTimeTicks = 0;
			long updateTimeTicks = 0;
			int totalSegments = 0;

			for (int i = 0; i < _bridgeCount; i++)
			{
				Vector3 startPos = GetBridgePosition(i, false, bridgeLength, config.BridgeWidth);
				Vector3 endPos = startPos + Vector3.right * bridgeLength;

				creationSw.Restart();
				GameObject container = BridgePooler.Instance.Get(BridgePartType.BridgeContainer);
				if (container == null)
				{
					UnityEngine.Debug.LogError($"//-- [BridgeBenchmarkTester] Failed to get BridgeContainer for bridge {i}");
					continue;
				}
				container.transform.SetParent(null);
				container.transform.position = startPos;
				creationSw.Stop();
				creationTimeTicks += creationSw.ElapsedTicks;

				if (!container.TryGetComponent<BridgeInstance>(out var bridge))
				{
					bridge = container.AddComponent<BridgeInstance>();
				}

				initSw.Restart();
				bridge.SetUseGPURendering(false);
				bridge.Initialize(config, false);
				initSw.Stop();
				initializationTimeTicks += initSw.ElapsedTicks;

				updateSw.Restart();
				bridge.UpdateBridge(startPos, endPos);
				updateSw.Stop();
				updateTimeTicks += updateSw.ElapsedTicks;

				totalSegments += bridge.SegmentCount;
				_createdBridges.Add(bridge);
			}

			sw.Stop();

			return new BenchmarkResult
			{
				mode = "CPU (GameObject)",
				totalTimeTicks = sw.ElapsedTicks,
				creationTimeTicks = creationTimeTicks,
				initializationTimeTicks = initializationTimeTicks,
				updateTimeTicks = updateTimeTicks,
				bridgeCount = _createdBridges.Count,
				totalSegments = totalSegments
			};
		}

		private BenchmarkResult RunGPUBenchmark(BridgeConfig config)
		{
			UnityEngine.Debug.Log("//-- [BridgeBenchmarkTester] Running GPU benchmark...");
			
			float bridgeLength = CalculateBridgeLength(config);
			
			Stopwatch sw = Stopwatch.StartNew();
			Stopwatch creationSw = new Stopwatch();
			Stopwatch initSw = new Stopwatch();
			Stopwatch updateSw = new Stopwatch();
			
			long creationTimeTicks = 0;
			long initializationTimeTicks = 0;
			long updateTimeTicks = 0;
			int totalSegments = 0;

			for (int i = 0; i < _bridgeCount; i++)
			{
				Vector3 startPos = GetBridgePosition(i, true, bridgeLength, config.BridgeWidth);
				Vector3 endPos = startPos + Vector3.right * bridgeLength;

				creationSw.Restart();
				GameObject container = BridgePooler.Instance.Get(BridgePartType.BridgeContainer);
				if (container == null)
				{
					UnityEngine.Debug.LogError($"//-- [BridgeBenchmarkTester] Failed to get BridgeContainer for bridge {i}");
					continue;
				}
				container.transform.SetParent(null);
				container.transform.position = startPos;
				creationSw.Stop();
				creationTimeTicks += creationSw.ElapsedTicks;

				if (!container.TryGetComponent<BridgeInstance>(out var bridge))
				{
					bridge = container.AddComponent<BridgeInstance>();
				}

				initSw.Restart();
				bridge.SetUseGPURendering(true);
				bridge.Initialize(config, false);
				initSw.Stop();
				initializationTimeTicks += initSw.ElapsedTicks;

				updateSw.Restart();
				bridge.UpdateBridge(startPos, endPos);
				updateSw.Stop();
				updateTimeTicks += updateSw.ElapsedTicks;

				totalSegments += bridge.SegmentCount;
				_createdBridges.Add(bridge);
			}

			sw.Stop();

			return new BenchmarkResult
			{
				mode = "GPU",
				totalTimeTicks = sw.ElapsedTicks,
				creationTimeTicks = creationTimeTicks,
				initializationTimeTicks = initializationTimeTicks,
				updateTimeTicks = updateTimeTicks,
				bridgeCount = _createdBridges.Count,
				totalSegments = totalSegments
			};
		}

		private Vector3 GetBridgePosition(int index, bool isGPU, float bridgeLength, float bridgeWidth)
		{
			int gridSize = Mathf.CeilToInt(Mathf.Sqrt(_bridgeCount));
			int x = index % gridSize;
			int z = index / gridSize;
			
			float xSpacing = bridgeLength;
			float zSpacing = bridgeWidth;
			
			float zOffset = isGPU ? -zSpacing * gridSize * 0.5f : zSpacing * gridSize * 0.5f;
			
			return new Vector3(
				(x - gridSize * 0.5f) * xSpacing,
				0f,
				zOffset + (z - gridSize * 0.5f) * zSpacing
			);
		}

		private void PrintBenchmarkResults(BenchmarkResult cpuResult, BenchmarkResult gpuResult, long totalMs, BridgeConfig config)
		{
			float bridgeLength = CalculateBridgeLength(config);
			
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("//-- ========================================");
			sb.AppendLine("//-- BRIDGE BENCHMARK RESULTS");
			sb.AppendLine("//-- ========================================");
			sb.AppendLine($"//-- Total Bridges Tested: {_bridgeCount}");
			sb.AppendLine($"//-- Bridge Pattern: Start + Filler + Middle + Filler + End");
			sb.AppendLine($"//-- Bridge Length: {bridgeLength:F3}m (Start:{config.StartDims.length:F3} + Filler:{config.FillerDims.length:F3} + Middle:{config.MiddleDims.length:F3} + Filler:{config.FillerDims.length:F3} + End:{config.EndDims.length:F3})");
			sb.AppendLine($"//-- Bridge Width: {config.BridgeWidth:F3}m");
			sb.AppendLine($"//-- Spacing: X={bridgeLength:F3}m (min), Z={config.BridgeWidth:F3}m (min)");
			sb.AppendLine($"//-- Total Benchmark Time: {totalMs}ms");
			sb.AppendLine();

			double frequency = Stopwatch.Frequency;

			PrintModeResults(sb, cpuResult, frequency);
			sb.AppendLine();
			PrintModeResults(sb, gpuResult, frequency);
			sb.AppendLine();

			sb.AppendLine("//-- === COMPARISON ===");
			if (cpuResult.totalTimeTicks > 0 && gpuResult.totalTimeTicks > 0)
			{
				double cpuTotalMs = cpuResult.totalTimeTicks / frequency * 1000.0;
				double gpuTotalMs = gpuResult.totalTimeTicks / frequency * 1000.0;
				double speedup = cpuTotalMs / gpuTotalMs;
				
				sb.AppendLine($"//-- Total Time: CPU={cpuTotalMs:F3}ms | GPU={gpuTotalMs:F3}ms | GPU is {speedup:F2}x faster");
				
				double cpuAvgMs = (cpuResult.totalTimeTicks / (double)cpuResult.bridgeCount) / frequency * 1000.0;
				double gpuAvgMs = (gpuResult.totalTimeTicks / (double)gpuResult.bridgeCount) / frequency * 1000.0;
				sb.AppendLine($"//-- Per-Bridge Avg: CPU={cpuAvgMs:F3}ms | GPU={gpuAvgMs:F3}ms | GPU is {cpuAvgMs / gpuAvgMs:F2}x faster");
			}

			if (cpuResult.updateTimeTicks > 0 && gpuResult.updateTimeTicks > 0)
			{
				double cpuUpdateMs = cpuResult.updateTimeTicks / frequency * 1000.0;
				double gpuUpdateMs = gpuResult.updateTimeTicks / frequency * 1000.0;
				double updateSpeedup = cpuUpdateMs / gpuUpdateMs;
				sb.AppendLine($"//-- Update Time: CPU={cpuUpdateMs:F3}ms | GPU={gpuUpdateMs:F3}ms | GPU is {updateSpeedup:F2}x faster");
			}

			sb.AppendLine($"//-- Total Segments: CPU={cpuResult.totalSegments} | GPU={gpuResult.totalSegments}");
			sb.AppendLine($"//-- Avg Segments per Bridge: CPU={cpuResult.totalSegments / (float)Mathf.Max(1, cpuResult.bridgeCount):F1} | GPU={gpuResult.totalSegments / (float)Mathf.Max(1, gpuResult.bridgeCount):F1}");
			sb.AppendLine("//-- ========================================");

			UnityEngine.Debug.Log(sb.ToString());
		}

		private void PrintModeResults(StringBuilder sb, BenchmarkResult result, double frequency)
		{
			sb.AppendLine($"//-- === {result.mode} MODE ===");
			sb.AppendLine($"//-- Bridges Created: {result.bridgeCount}");
			sb.AppendLine($"//-- Total Segments: {result.totalSegments}");
			
			double totalMs = result.totalTimeTicks / frequency * 1000.0;
			double avgMs = (result.totalTimeTicks / (double)Mathf.Max(1, result.bridgeCount)) / frequency * 1000.0;
			sb.AppendLine($"//-- Total Time: {result.totalTimeTicks} ticks ({totalMs:F3}ms)");
			sb.AppendLine($"//-- Average per Bridge: {avgMs:F3}ms");
			
			double creationMs = result.creationTimeTicks / frequency * 1000.0;
			double initMs = result.initializationTimeTicks / frequency * 1000.0;
			double updateMs = result.updateTimeTicks / frequency * 1000.0;
			
			sb.AppendLine($"//-- Creation Time: {result.creationTimeTicks} ticks ({creationMs:F3}ms) | Avg: {creationMs / Mathf.Max(1, result.bridgeCount):F3}ms");
			sb.AppendLine($"//-- Initialization Time: {result.initializationTimeTicks} ticks ({initMs:F3}ms) | Avg: {initMs / Mathf.Max(1, result.bridgeCount):F3}ms");
			sb.AppendLine($"//-- Update Time: {result.updateTimeTicks} ticks ({updateMs:F3}ms) | Avg: {updateMs / Mathf.Max(1, result.bridgeCount):F3}ms");
		}

		public void ClearAllBridges()
		{
			foreach (var bridge in _createdBridges)
			{
				if (bridge == null) continue;
				if (bridge.gameObject == null) continue;

				bridge.ResetBridge();
				BridgePooler.Instance?.ReturnToPool(bridge.gameObject, BridgePartType.BridgeContainer);
			}
			_createdBridges.Clear();
		}

		private struct BenchmarkResult
		{
			public string mode;
			public long totalTimeTicks;
			public long creationTimeTicks;
			public long initializationTimeTicks;
			public long updateTimeTicks;
			public int bridgeCount;
			public int totalSegments;
		}
	}
}
