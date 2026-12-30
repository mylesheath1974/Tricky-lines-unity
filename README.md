# Alpine Shred

Gate 1 sandbox: `Assets/Scenes/Gate1_VerticalSlice.unity`.

## Controls

Press **H** in Play Mode to toggle the in-game help overlay. **F1** toggles the perf overlay.

### Ground
- **A/D** or **Left/Right**: carve
- **Hold Space**, then release: ollie. A full ollie hangs about 1.0-1.2 seconds
- **Hold Space** before a kicker and release on the lip: bigger pop
- **Shift** or the **BOOST** touch button: spend the boost meter for extra speed. The sandbox starts with the meter full
- **U** or the **FILL** button (Editor / development builds): fill the meter and open the Uber window
- **Q**: shove

### Air
- **A/D** or **Left/Right**: spin 180 / 360 / 540 / 720
- **W** or **Up**: front flip
- **S** or **Down**: back flip
- **Hold Space** plus a direction: grab
  - no direction: Indy
  - Left: Mute
  - Right: Melon
  - Up: Method
  - Down: Stalefish
  - tap Space again while grabbing: Nose grab
- **E** or the **UBER** button: start an Uber trick while the Uber window is open

The run has five kickers, spaced so you hit one every 6-8 seconds. Sizes vary; the biggest hangs about 2.5-3 seconds.

Land cleanly to fill the boost meter. The sandbox starts the meter at 100% and opens the Uber window so boost and Uber can be tested immediately. Pressing E on the ground during that window pops a jump and starts the Uber. Each landed Uber lights the next TRICKY letter. Six letters give infinite boost for the run.

**T**, or **Alpine Shred / Run Trick Demo**, runs the autopilot demo and writes PASS/FAIL to `Logs/trickdemo.txt`.
