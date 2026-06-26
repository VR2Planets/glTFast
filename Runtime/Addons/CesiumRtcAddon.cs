// SPDX-FileCopyrightText: 2023-2026 VR2Planets and the glTFast authors
// SPDX-License-Identifier: Apache-2.0

using GLTFast;
using GLTFast.Addons;
using GLTFast.Schema;
using Unity.Mathematics;
using UnityEngine;

namespace Vr2Planets.GltfastAddons
{
    /// <summary>
    /// Declares CESIUM_RTC as a supported glTF extension so glTFast does not log it as
    /// unsupported. The extension payload is declared on
    /// <see cref="GLTFast.Schema.RootExtensions"/> (the default JsonUtility parser can
    /// only deserialize root extensions into concrete fields) and read via
    /// <see cref="GltfImportCesiumRtcExtensions.GetCesiumRtcCenter"/>.
    /// </summary>
    public class CesiumRtcAddon : ImportAddon<CesiumRtcAddonInstance>
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            ImportAddonRegistry.RegisterImportAddon(new CesiumRtcAddon());
        }
    }

    /// <summary>
    /// Per-import instance. Carries no decoding logic; it only advertises support for
    /// the CESIUM_RTC extension.
    /// </summary>
    public class CesiumRtcAddonInstance : ImportAddonInstance
    {
        public const string ExtensionName = "CESIUM_RTC";

        public override void Dispose() { }

        public override bool SupportsGltfExtension(string extensionName) => extensionName == ExtensionName;

        public override void Inject(GltfImportBase gltfImport) => gltfImport.AddImportAddonInstance(this);

        public override void Inject(IInstantiator instantiator) { }
    }

    /// <summary>
    /// Reads the CESIUM_RTC center of an imported glTF, converted to Unity's coordinate
    /// system. The caller is responsible for applying it as a translation (the original
    /// support was intentionally "read-only / hacky").
    /// </summary>
    public static class GltfImportCesiumRtcExtensions
    {
        public static double3? GetCesiumRtcCenter(this IGltfReadable<Root> gltf)
        {
            var center = gltf?.GetSourceRoot()?.Extensions?.CESIUM_RTC?.center;
            if (center is { Length: 3 })
            {
                // Cesium ECEF axes -> Unity (handedness flip + Y/Z swap).
                return new double3(-center[0], center[2], -center[1]);
            }

            return null;
        }
    }
}
