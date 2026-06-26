// SPDX-FileCopyrightText: 2023-2026 VR2Planets and the glTFast authors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Threading;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Addons;
using GLTFast.Schema;
using Unity.Collections;
using UnityEngine;
using Vizario;                  // TurboJPEGLib (precompiled, auto-referenced)
using Vr2Planets.Common.WebP;   // WebPLib (asmdef "WebPLib")

namespace Vr2Planets.GltfastAddons
{
    /// <summary>
    /// glTFast import add-on that decodes JPEG (via TurboJPEG) and WebP (via libwebp)
    /// off the main thread.
    ///
    /// This is the port of the former inline decoder that used to live directly in
    /// <c>GltfImport.cs</c> (3 patched call sites + a private <c>LoadImage</c> method),
    /// before upstream refactored image loading into the pluggable
    /// <see cref="ITextureImageLoader"/> / add-on architecture. By implementing the
    /// loader as an add-on we no longer edit any upstream file.
    /// </summary>
    public class Vr2PlanetsTextureLoaderAddon : ImportAddon<Vr2PlanetsTextureLoaderAddonInstance>
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            ImportAddonRegistry.RegisterImportAddon(new Vr2PlanetsTextureLoaderAddon());
        }
    }

    /// <summary>
    /// Per-import instance doing the actual decoding. A single add-on handles both
    /// JPEG and WebP (selection by magic bytes); all other formats fall through to
    /// glTFast's default loaders (PNG via ImageConversion, KTX, ...).
    /// </summary>
    public class Vr2PlanetsTextureLoaderAddonInstance : ImportAddonInstance, ITextureImageLoader
    {
        public override void Dispose() { }

        // Not tied to a glTF texture extension: detection is content-based.
        public override bool SupportsGltfExtension(string extensionName) => false;

        public override void Inject(GltfImportBase gltfImport) => gltfImport.AddImportAddonInstance(this);

        public override void Inject(IInstantiator instantiator) { }

        // Selection by glTF texture extension is unused (we intercept by content).
        public bool IsAbleToLoad(TextureBase texture, out int imageIndex)
        {
            imageIndex = -1;
            return false;
        }

        // Take over all JPEG and WebP images. PNG and the rest are left to upstream.
        public bool IsAbleToLoad(ReadOnlySpan<byte> data)
        {
            return IsJpeg(data) || ImageFormatDetection.IsWebP(data);
        }

        public async Task<ImageResult> LoadImage(
            NativeArray<byte>.ReadOnly data,
            bool linear,
            bool readable,
            bool generateMipMaps,
            CancellationToken cancellationToken)
        {
            // The native bindings expect a managed byte[].
            var bytes = data.ToArray();
            var jpeg = IsJpeg(bytes);

            int width = 1, height = 1;
            NativeArray<ushort> pixels = default;

            await Task.Run(() =>
            {
                byte[] argb;
                if (jpeg)
                {
                    var properties = new TurboJPEGLib.DecompressionProperties
                    {
                        DesiredOutputColorSpace = TurboJPEGLib.COLORSPACE.TJPF_ARGB
                    };
                    argb = TurboJPEGLib.TurboJPEG_decompress(bytes, out width, out height, properties);
                }
                else
                {
                    argb = WebPLib.DecompressARGB(bytes, out width, out height);
                }

                // Pack into RGB565 (16 bpp, half the memory of ARGB32). Alpha is
                // dropped: every texture in our context is opaque. RGB565 is the native
                // Quest/Vulkan format (R5G6B5_UNormPack16). No manual vertical flip: we
                // report IsYFlipped=true so the pipeline handles orientation, which keeps
                // this a linear, cache-friendly loop.
                var pixelCount = width * height;
                pixels = new NativeArray<ushort>(pixelCount, Allocator.Persistent);
                for (var i = 0; i < pixelCount; i++)
                {
                    var o = i * 4;          // decoder output byte order: [A, R, G, B]
                    int r = argb[o + 1];
                    int g = argb[o + 2];
                    int b = argb[o + 3];
                    pixels[i] = (ushort)(((r & 0xF8) << 8) | ((g & 0xFC) << 3) | (b >> 3));
                }
            }, cancellationToken);

            var texture = new Texture2D(width, height, TextureFormat.RGB565, generateMipMaps, linear);
            texture.SetPixelData(pixels, 0);
            texture.Apply(generateMipMaps, !readable);
            pixels.Dispose();

            return new ImageResult(texture, isYFlipped: true);
        }

        static bool IsJpeg(ReadOnlySpan<byte> d) => d.Length > 1 && d[0] == 0xFF && d[1] == 0xD8;
        static bool IsJpeg(byte[] d) => d.Length > 1 && d[0] == 0xFF && d[1] == 0xD8;
    }
}
