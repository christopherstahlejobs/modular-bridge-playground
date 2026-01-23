# modular-bridge-playground
A unity project for a playground environment testing modular bridges.

### how to demo

* Scenes/Demo and hit play. You can demo placing bridges with either a more CPU-oriented approach or GPU-oriented approach by toggling this button before placing a new bridge. I'm going to refer to the former as "Cpu bridges and the latter as "Gpu bridges".
* I did this because I thought it would be nice to explore the "unity developer's first instinct way" to do this (cpu mode) and then a more thought-out solution (gpu mode). I thought it would be nice to present both of these for a discussion.
<img width="915" height="243" alt="bridge preview toggle" src="https://github.com/user-attachments/assets/f4f9d921-348f-4093-a8a2-4d58046b0b61" />


* You can do a performance benchmark on creating a bridge by pressing "**T**" to **T**oggle the listener on. Then by pressing "B" to build a bridge. Then by expanding/contracting that bridge rapidly before placing it.
Then press "**G**" to toggle to **G**PU mode, repeat with that bridge. Finally, press "**S**" to get a **S**ummary of metrics compared with each other. Video demo below: 
<img width="743" height="269" alt="image" src="https://github.com/user-attachments/assets/7e197010-a792-4ba5-ade9-693a6c4c2cfb" />


https://github.com/user-attachments/assets/a62e6963-9279-4a53-93fe-1987382fdfdb





* You can do another benchmark, spawning in X bridges in either CPU or GPU mode by pressing "**R**" to **R**un it.
  <img width="506" height="244" alt="image" src="https://github.com/user-attachments/assets/549d38f0-90ad-4f01-a662-1398b6039f28" />
You should expect GPU mode to be faster with more bridges. Like this --> <img width="324" height="92" alt="image" src="https://github.com/user-attachments/assets/48b9167c-e49d-4bab-8981-360739ee7374" />
Maybe not the most realistic test, but you can disable the "Auto Cleanup" button to leave all the gpu bridges on screen and then step through the frame debugger to see the instanced mesh rendering is working as you would expect.


https://github.com/user-attachments/assets/bad7a2c0-5c50-4111-b796-3a4394dd4e65

* You can do another little test here to see when we are repacking data to send to the gpu to redraw when drawing by the enabling debug info toggle. It is as you expect, we only repack and uplaod to gpu when there is a change.
You can also do this on cpu mode and it will show you we are trying to be as efficient as possible with Get() and ReturnToPool() operations.


https://github.com/user-attachments/assets/f4638adb-8cdc-4184-9c1b-bd74a4a4f3c5


### bridge project notes

Inspiration
* Age of mythology/Age of empires wall building
* Northgaard building

Setup
* Universal 3D template
* Had to rollback my version of plastic scm to fix compilation errors with this version of unity
* Extracted material, fbx into prefabs
* Setup material textures using Gimp
* Adjusted colliders

Features
* Bridge placement
* Bridge Validation
* Bridge 'juice' (preview shader, animation, SFX)
* Bridge editing after placement
* Configurable settings
* Editor tool for baking cached values
* Toggle the Bridge Preview Container to build with more CPU or GPU power
* Use Bridge Performance Tester to show perf data after building with CPU and GPU modes to compare metrics
* Custom shader to work with RenderMeshIndirect()

Perf:
* Avoid AddComponent, GetComponent, Instantiate, Destroy at building time when possible
* Create preview prefabs, avoid iterating to apply/remove preview material
* Caches for O(1) time, reduced allocs, GC pressure
* Layers for raycasting
* Batching and uploading mesh draws to the GPU

Possible Future Improvements
* Flat hierarchy for builds
* Jobs system for drawing the gpu bridges
* Combine meshes at placement time
* Compute shader for packing the datas (had this in one commit, was a 200% speedup)
* Grid/Hex framework to build objects into, check IsOccupied to reduce physics overhead.
* Rename start and end prefabs to avoid the nasty 180* rotation
* Make object pool more rigid, returning a BridgeInstance and AudioPooler to avoid those GetComponent calls.

Concerns
* Pool exhaustion
* Buffer length/memory management
* Logging makes code harder to read

Unsupported Features
* Deleting placed bridge not supported

Known Issues
* Clicking out of the game window, then directly onto a start/end piece to edit the bridge will cause the bridge to "jump"
* Clicking a placed bridge's start piece rather than its end piece yields incorrect results
* Unity will warn when viewing the custom shader material.
* Light/Shadow passes on instanced shader needs improvements
* CommandBuffer: built-in render texture type 3 not found while executing  (SetRenderTarget depth buffer)
UnityEngine.GUIUtility:ProcessEvent (int,intptr,bool&) is a warning in this unity version when using urp - it can be stopped by disabling Gizmos on the Game tab

Sources
* https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Graphics.RenderMeshIndirect.html
* https://docs.unity3d.com/6000.3/Documentation/Manual/class-ComputeShader.html
* https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Graphics.DrawMeshInstancedIndirect.html
-----------

