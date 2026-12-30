using System;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // After the robots and Bob have moved everything, so that a hat never lags behind its robot.
    [DefaultExecutionOrder(230)]
    public class HangarHats : MonoBehaviour
    {
        public Action follow;

        void LateUpdate() { if (follow != null) follow(); }
    }
}
