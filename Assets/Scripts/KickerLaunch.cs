using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Lip trigger for an SSX kicker. Launch speed is sized so the hang time
    /// matches the ramp, and the rider keeps downhill speed into the jump.
    /// </summary>
    public class KickerLaunch : MonoBehaviour
    {
        public float launchSpeed = 21.5f;
        public float lipHeight = 3.4f;
        public int sizeIndex = 1;
        public float targetAirtime = 2f;
    }
}
