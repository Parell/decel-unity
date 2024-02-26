using UnityEngine;

namespace Decel
{
    public static class QuaternionExtensions
    {
        // Copyright 2016 Max Kaufmann (max.kaufmann@gmail.com)
        // Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files
        // (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, 
        // merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is 
        // furnished to do so, subject to the following conditions:
        // The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
        // THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES 
        // OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE 
        // LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR 
        // IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

        public static Quaternion SmoothDamp(Quaternion from, Quaternion to, ref Vector3 currentVelocity, float smoothtime)
        {
            if (Time.deltaTime < Mathf.Epsilon) return from;

            var Spin = new Quaternion(currentVelocity.x, currentVelocity.y, currentVelocity.z, 0f) * from;
            var deriv = new Quaternion(0.5f * Spin.x, 0.5f * Spin.y, 0.5f * Spin.z, 0.5f * Spin.w);

            // Account for double-cover
            var Dot = Quaternion.Dot(from, to);
            var Multi = Dot > 0f ? 1f : -1f;
            to.x *= Multi;
            to.y *= Multi;
            to.z *= Multi;
            to.w *= Multi;

            // Smooth damp (nlerp approx)
            var Result = new Vector4(
                Mathf.SmoothDamp(from.x, to.x, ref deriv.x, smoothtime),
                Mathf.SmoothDamp(from.y, to.y, ref deriv.y, smoothtime),
                Mathf.SmoothDamp(from.z, to.z, ref deriv.z, smoothtime),
                Mathf.SmoothDamp(from.w, to.w, ref deriv.w, smoothtime)
            ).normalized;

            // Ensure deriv is tangent
            var derivError = Vector4.Project(new Vector4(deriv.x, deriv.y, deriv.z, deriv.w), Result);
            deriv.x -= derivError.x;
            deriv.y -= derivError.y;
            deriv.z -= derivError.z;
            deriv.w -= derivError.w;

            var outresult = deriv * Quaternion.Inverse(from);
            currentVelocity = new Vector3(2f * outresult.x, 2f * outresult.y, 2f * outresult.z);

            return new Quaternion(Result.x, Result.y, Result.z, Result.w);
        }
    }
}
