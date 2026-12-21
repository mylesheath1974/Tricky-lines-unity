# Tricky Lines — Gate 1 iPhone Vertical Slice ($0 Setup)

Your Gate 1 Unity URP Mobile project is scaffolded and ready with Jett v2's upgraded Humanoid model, glossy cyan goggles, twin-tip snowboard, 6 animation clips, 5 pack rivals, a 1,200m SSX-inspired neon stadium slope (kickers, grind rails, checkpoints, finish archway), 0.35x slow-mo Uber Tricks, shove knockdowns, and iPhone touch controls.

## 5 Steps to Play on Your iPhone for $0

1. **Open Free in Unity Hub**
   - Install **Unity Hub** (free) and **Unity 2022.3 LTS** (or **Unity 6**) with the **iOS Build Support** module checked.
   - Click **Add → Add project from disk** and select this folder (`tricky-lines-unity`).
   - Confirm the project is using **URP** (`Universal Render Pipeline/Lit`). If materials look pink, assign the URP asset under **Edit → Project Settings → Graphics**.

2. **Build the Playable Scene in 1 Click**
   - Once Unity opens, click the top menu bar:
     **`Tricky Lines → Build Gate 1 Vertical Slice`**
     (same builder is also available as **`Tricky Lines → Build Vertical Slice Scene`**)
   - This automatically:
     - Configures `jett_rigged_v2.fbx` as a **Humanoid** Avatar and imports `Idle_Lounge`, `Carve_Flow`, `Jump_Indy_Grab`, `Uber_Superman`, `Rail_Grind_Balance`, and `Shove_Check`
     - Builds `JettAnimator.controller` and binds `JettAnimatorBridge`
     - Applies URP Lit materials for Jett's jacket, mirrored cyan goggles, and cyan/white board base
     - Builds the sparkling snow slope, aurora alpine skybox, snow-capped pines, cliff walls, neon stadium props, fireworks, ACES/Bloom/Vignette post, carve spray, and Uber cyan/magenta trail
     - Wires arcade camera juice (speed/Uber FOV, big-air pull-back, landing punch, hit-stop, radial speed lines) plus bold SSX trick popups
     - Places Jett + 5 pack rivals and the iPhone touch HUD

3. **Test Right Away in Unity Editor (Play Mode)**
   - Press **Play** (▶).
   - **Keyboard test controls:** `A / D` (or Left/Right) to carve & spin, hold & release `Space` to charge jump (hold `Space` in mid-air to Grab), `Q / E` to Shove rivals left/right, `Shift` to Boost, and `F` when the **TRICKY** bar is full to fire a **0.35x slow-mo Uber Trick**.
   - Jett should idle/carve on snow, grab in the air, Superman during Uber, balance on rails, and play the shove check when you swipe a rival.
   - Watch for aurora sky, neon arches, trick callouts (`INDY GRAB`, `RAIL GRIND!`, `SHOVE KO!`, `TRICKY!`), speed-line FOV kick, and finish-line fireworks.

4. **Switch Platform to iOS & Export Xcode Project**
   - Go to **`File → Build Settings → iOS → Switch Platform`**.
   - Click **`Build`** and save the Xcode project folder on your Mac.

5. **Run on Your iPhone for $0 via Xcode**
   - Open the generated `Unity-iPhone.xcodeproj` in **Xcode** (free on Mac App Store).
   - Plug in your iPhone via USB, go to **Signing & Capabilities → Team**, select your free Apple ID (no $99 Developer account needed for local testing), and hit **▶ Run**!

---
**Included Assets & Scripts:**
- `Assets/Characters/Jett/jett_rigged_v2.fbx` — Upgraded Humanoid Jett (smoothed silhouette, cyan goggles, twin-tip board) with 6 embedded clips
- `Assets/Characters/Jett/jett_diffuse_v2.png` & `jett_board_base_v2.png` — 1024 body diffuse + cyan/white board-base graphic
- `Assets/Characters/Jett/jett_rigged.fbx` & `jett_board.fbx` — v1 fallback assets kept so older references stay intact
- `Assets/Shaders/TrickySnowURP.shader` — Mobile URP sparkling snow shader
- `Assets/Shaders/TrickyAlpineSkyboxURP.shader` — Procedural midnight aurora alpine skybox
- `Assets/Scripts/CourseArtDressing.cs` — Procedural pines, cliffs, mountains, neon gates/arches/banners
- `Assets/Scripts/ArcadeCameraJuice.cs` — Speed/Uber FOV, big-air framing, landing punch, hit-stop, speed lines
- `Assets/Scripts/TrickPopupHUD.cs` — SSX-style arcade trick callouts and combo feedback
- `Assets/Scripts/TrickyFireworksDirector.cs` — Uber and finish-line firework bursts
- `Assets/Scripts/JettAnimatorBridge.cs` — Crossfades Jett's clips from live ride state
- `Assets/Scripts/SnowboardController.cs` — Carving, boost, jump charge, mid-air spins/flips/grabs, rail grind snap & balance
- `Assets/Scripts/UberTrickSystem.cs` — Segmented `T-R-I-C-K-Y` meter, 0.35x slow-mo Uber Tricks, swing-around `UberCameraRig`
- `Assets/Scripts/PackRivalAI.cs` & `RagdollShoveHandler.cs` — 5 rubber-banded pack rivals + shove/knockdown & timed recovery
- `Assets/Scripts/VerticalSliceSlope.cs` — 1,200m alpine stadium slope with start gate, kickers, grind rails, checkpoints, finish gate
- `Assets/Scripts/MobileTouchHUD.cs` — iPhone landscape touch controls + slanted arcade HUD
- `Assets/Scripts/Editor/VerticalSliceSceneBuilder.cs` — 1-click scene, Humanoid, Animator, URP materials, and neon stadium setup
