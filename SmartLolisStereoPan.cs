using System;

namespace VPet.Plugin.SmartLolis
{
    internal static class SmartLolisStereoPan
    {
        internal static double Calculate(double centerX, double screenLeft, double screenWidth)
        {
            if (!double.IsFinite(centerX) || !double.IsFinite(screenLeft) || !double.IsFinite(screenWidth) || screenWidth <= 0) return 0;
            // Keep a little signal in the opposite speaker even at the screen edge.
            return Math.Clamp(((centerX - screenLeft) / screenWidth * 2 - 1) * 0.85, -0.85, 0.85);
        }
    }
}
