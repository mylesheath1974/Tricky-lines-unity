# Tricky Lines — Gate 1 iPhone Vertical Slice ($0 Setup)

Your Gate 1 Unity URP Mobile project is scaffolded and ready with Jett's cleaned 22-bone Humanoid rig, his cyan/charcoal twin-tip snowboard, 5 pack rivals, a 1,200m SSX-inspired stadium slope (kickers, grind rails, checkpoints, finish archway), 0.35x slow-mo Uber Tricks, shove knockdowns, and iPhone touch controls.

## 5 Steps to Play on Your iPhone for $0

1. **Open Free in Unity Hub**
   - Install **Unity Hub** (free) and **Unity 2022.3 LTS** (or **Unity 6**) with the **iOS Build Support** module checked.
   - Click **Add → Add project from disk** and select this folder (`tricky-lines-unity`).

2. **Build the Playable Scene in 1 Click**
   - Once Unity opens, click the top menu bar:
     **`Tricky Lines → Build Gate 1 Vertical Slice`**
   - This automatically configures `jett_rigged.fbx` as a **Humanoid** Avatar, builds the 1,200m alpine slope, places Jett + his snowboard + 5 pack rivals, sets up URP lighting, snow FX, the chase/Uber camera, and the iPhone touch HUD.

3. **Test Right Away in Unity Editor (Play Mode)**
   - Press **Play** (▶).
   - **Keyboard test controls:** `A / D` (or Left/Right) to carve & spin, hold & release `Space` to charge jump (hold `Space` in mid-air to Grab), `Q / E` to Shove rivals left/right, `Shift` to Boost, and `F` when the **TRICKY** bar is full to fire a **0.35x slow-mo Uber Trick**.

4. **Switch Platform to iOS & Export Xcode Project**
   - Go to **`File → Build Settings → iOS → Switch Platform`**.
   - Click **`Build`** and save the Xcode project folder on your Mac.

5. **Run on Your iPhone for $0 via Xcode**
   - Open the generated `Unity-iPhone.xcodeproj` in **Xcode** (free on Mac App Store).
   - Plug in your iPhone via USB, go to **Signing & Capabilities → Team**, select your free Apple ID (no $99 Developer account needed for local testing), and hit **▶ Run**!

---
**Included Assets & Scripts:**
- `Assets/Characters/Jett/jett_rigged.fbx` & `jett_rigged.glb` — Cleaned 1-island mesh (3,317 verts, 6,636 tris), 22-bone Humanoid rig (0 unweighted verts), toggleable `jett_goggles` mesh
- `Assets/Characters/Jett/jett_board.fbx` & `jett_board.glb` — Stylized SSX twin-tip snowboard with bindings
- `Assets/Scripts/SnowboardController.cs` — Carving, boost, jump charge, mid-air spins/flips/grabs, rail grind snap & balance
- `Assets/Scripts/UberTrickSystem.cs` — Segmented `T-R-I-C-K-Y` meter, 0.35x slow-mo Uber Tricks, swing-around `UberCameraRig`
- `Assets/Scripts/PackRivalAI.cs` & `RagdollShoveHandler.cs` — 5 rubber-banded pack rivals + shove/knockdown & timed recovery
- `Assets/Scripts/VerticalSliceSlope.cs` — 1,200m alpine stadium slope with start gate, kickers, grind rails, checkpoints, finish gate
- `Assets/Scripts/MobileTouchHUD.cs` — iPhone landscape touch controls + slanted arcade HUD
- `Assets/Scripts/Editor/VerticalSliceSceneBuilder.cs` — 1-click scene & Humanoid setup menu
