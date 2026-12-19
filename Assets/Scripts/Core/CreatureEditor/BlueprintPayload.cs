using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A <see cref="CreatureBlueprint"/> packed small enough to replicate with a player's bug: species, the spine's pegs and
    /// rest link, body base and accent colours, body pattern, and every placed attachment (part, place on the body,
    /// rotation, scale, mirroring and colour). Values are quantized to 16 bits (pegs to about 0.1 mm, angles to about
    /// 0.006 degrees), part ids travel as their index in <see cref="PartCatalog.All"/> under a fingerprint of the catalog,
    /// and the bytes go out as Base64 text. The name is not sent. A payload never holds more than
    /// <see cref="MaxAttachments"/> attachments, <see cref="MaxRawBytes"/> bytes or <see cref="MaxEncodedChars"/>
    /// characters. Decoding never throws: anything oversized, truncated, padded, from another catalog or for an unknown
    /// species is refused whole (the bug shows its default species model), unknown part indices are dropped, and the
    /// result goes through <see cref="CreatureBlueprint.Sanitize"/> so every peg and size is clamped.
    /// </summary>
    public static class BlueprintPayload
    {
        public const byte FormatVersion = 1;
        /// <summary>Most attachments a payload carries; a mirrored pair is one attachment (two placed parts).</summary>
        public const int MaxAttachments = 64;
        /// <summary>Fixed bytes: version, species, catalog fingerprint, pattern, two colours, rest link, peg count, then (after the pegs) the attachment count.</summary>
        public const int HeaderBytes = 15;
        public const int PegBytes = 10;
        public const int AttachmentBytes = 19;
        /// <summary>The largest payload before Base64: a full spine and <see cref="MaxAttachments"/> attachments.</summary>
        public const int MaxRawBytes = HeaderBytes + BodySpine.MaxPegs * PegBytes + MaxAttachments * AttachmentBytes;
        /// <summary>The longest payload text accepted (Base64 of <see cref="MaxRawBytes"/>).</summary>
        public const int MaxEncodedChars = (MaxRawBytes + 2) / 3 * 4;

        private const byte NoPattern = 0xFF;
        private const byte FlagMirrored = 1;
        private const byte FlagCustomColor = 2;

        private static readonly ushort catalogFingerprint = Fingerprint();

        /// <summary>A 16-bit hash of every catalog part id and slot, so machines on different catalogs never misread indices.</summary>
        public static ushort CatalogFingerprint => catalogFingerprint;

        /// <summary>
        /// Packs <paramref name="blueprint"/> (a sanitized copy; the original is untouched). False, with a reason the player
        /// can read, for a missing blueprint or one with more than <see cref="MaxAttachments"/> attachments.
        /// </summary>
        public static bool TryEncode(CreatureBlueprint blueprint, out string payload, out string problem)
        {
            payload = "";
            problem = "";
            if (blueprint == null)
            {
                problem = "no creature";
                return false;
            }
            CreatureBlueprint copy = blueprint.Clone();
            copy.Sanitize();
            int count = copy.AttachmentCount;
            if (count > MaxAttachments)
            {
                problem = "it has " + count + " parts placed and online play carries at most " + MaxAttachments;
                return false;
            }

            BodySpine spine = copy.Spine;
            var bytes = new byte[HeaderBytes + spine.PegCount * PegBytes + count * AttachmentBytes];
            int at = 0;
            Put(bytes, ref at, FormatVersion);
            Put(bytes, ref at, (byte)copy.Species);
            Put16(bytes, ref at, catalogFingerprint);
            int pattern = IndexOf(copy.BodyPatternId);
            Put(bytes, ref at, pattern < 0 ? NoPattern : (byte)pattern);
            PutRgb(bytes, ref at, copy.BodyBaseColor);
            PutRgb(bytes, ref at, copy.BodyAccentColor);
            Put16(bytes, ref at, Quantize(spine.RestLink, BodySpine.MinRestLink, BodySpine.MaxRestLink));
            Put(bytes, ref at, (byte)spine.PegCount);
            for (int i = 0; i < spine.PegCount; i++)
            {
                BodyPeg peg = spine.GetPeg(i);
                Put16(bytes, ref at, QuantizeAxis(peg.Position.x));
                Put16(bytes, ref at, QuantizeAxis(peg.Position.y));
                Put16(bytes, ref at, QuantizeAxis(peg.Position.z));
                Put16(bytes, ref at, Quantize(peg.RadiusX, BodySpine.MinRadius, BodySpine.MaxRadius));
                Put16(bytes, ref at, Quantize(peg.RadiusY, BodySpine.MinRadius, BodySpine.MaxRadius));
            }
            Put(bytes, ref at, (byte)count);
            for (int i = 0; i < count; i++)
            {
                PartAttachment a = copy.Attachments[i];
                // Sanitize leaves only catalog parts, so every index is real.
                Put(bytes, ref at, (byte)IndexOf(a.PartId));
                Put16(bytes, ref at, Quantize(a.SpineT, 0f, 1f));
                Put16(bytes, ref at, QuantizeAngle(a.AngleDeg));
                Put16(bytes, ref at, Quantize(a.SurfaceOffset, PartAttachment.MinSurfaceOffset, PartAttachment.MaxSurfaceOffset));
                Put16(bytes, ref at, QuantizeAngle(a.LocalEuler.x));
                Put16(bytes, ref at, QuantizeAngle(a.LocalEuler.y));
                Put16(bytes, ref at, QuantizeAngle(a.LocalEuler.z));
                Put16(bytes, ref at, Quantize(a.Scale, PartAttachment.MinScale, PartAttachment.MaxScale));
                byte flags = 0;
                if (a.Mirrored) flags |= FlagMirrored;
                if (a.UseCustomColor) flags |= FlagCustomColor;
                Put(bytes, ref at, flags);
                PutRgb(bytes, ref at, a.Color);
            }
            payload = Convert.ToBase64String(bytes);
            return true;
        }

        /// <summary>The payload for <paramref name="blueprint"/>, or empty (the default species model) when it cannot be packed.</summary>
        public static string EncodeOrEmpty(CreatureBlueprint blueprint) =>
            TryEncode(blueprint, out string payload, out _) ? payload : "";

        /// <summary>
        /// Unpacks <paramref name="payload"/> into a sanitized blueprint. False (and null) for empty text, which means the
        /// default model, and for anything malformed, oversized or from another catalog, with the reason in
        /// <paramref name="problem"/>. True even when unknown part indices were dropped; <paramref name="problem"/> then says how many.
        /// </summary>
        public static bool TryDecode(string payload, out CreatureBlueprint blueprint, out string problem)
        {
            blueprint = null;
            problem = "";
            if (string.IsNullOrEmpty(payload)) return false;
            if (payload.Length > MaxEncodedChars)
            {
                problem = "payload too long (" + payload.Length + " > " + MaxEncodedChars + " characters)";
                return false;
            }
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(payload);
            }
            catch (FormatException)
            {
                problem = "payload is not Base64";
                return false;
            }
            if (bytes.Length > MaxRawBytes || bytes.Length < HeaderBytes)
            {
                problem = "payload is " + bytes.Length + " bytes";
                return false;
            }

            int at = 0;
            if (Get(bytes, ref at) != FormatVersion)
            {
                problem = "unknown payload version";
                return false;
            }
            byte speciesByte = Get(bytes, ref at);
            if (!Enum.IsDefined(typeof(SpeciesId), (int)speciesByte))
            {
                problem = "unknown species " + speciesByte;
                return false;
            }
            if (Get16(bytes, ref at) != catalogFingerprint)
            {
                problem = "built with a different parts catalog";
                return false;
            }
            byte pattern = Get(bytes, ref at);
            Color32 baseColor = GetRgb(bytes, ref at);
            Color32 accentColor = GetRgb(bytes, ref at);
            float restLink = Dequantize(Get16(bytes, ref at), BodySpine.MinRestLink, BodySpine.MaxRestLink);
            int pegCount = Get(bytes, ref at);
            if (pegCount < BodySpine.MinPegs || pegCount > BodySpine.MaxPegs)
            {
                problem = "spine has " + pegCount + " pegs";
                return false;
            }
            // The attachment count byte sits right after the pegs: check the whole length before reading on.
            int countAt = at + pegCount * PegBytes;
            if (countAt >= bytes.Length)
            {
                problem = "payload is cut short";
                return false;
            }
            int count = bytes[countAt];
            if (count > MaxAttachments)
            {
                problem = count + " attachments (at most " + MaxAttachments + ")";
                return false;
            }
            if (bytes.Length != countAt + 1 + count * AttachmentBytes)
            {
                problem = "payload length does not match its contents";
                return false;
            }

            var pegs = new List<BodyPeg>(pegCount);
            for (int i = 0; i < pegCount; i++)
            {
                var position = new Vector3(DequantizeAxis(Get16(bytes, ref at)), DequantizeAxis(Get16(bytes, ref at)), DequantizeAxis(Get16(bytes, ref at)));
                float radiusX = Dequantize(Get16(bytes, ref at), BodySpine.MinRadius, BodySpine.MaxRadius);
                float radiusY = Dequantize(Get16(bytes, ref at), BodySpine.MinRadius, BodySpine.MaxRadius);
                pegs.Add(new BodyPeg(position, radiusX, radiusY));
            }
            BodySpine spine = BodySpine.FromPegs(pegs, restLink);
            if (spine == null)
            {
                problem = "spine is unusable";
                return false;
            }
            at++; // the attachment count, read above

            var species = (SpeciesId)speciesByte;
            var result = new CreatureBlueprint(null, species, spine)
            {
                BodyBaseColor = baseColor,
                BodyAccentColor = accentColor,
                BodyPatternId = pattern < PartCatalog.All.Length ? PartCatalog.All[pattern].Id : CreatureBodyPattern.PlainId,
            };
            int dropped = 0;
            for (int i = 0; i < count; i++)
            {
                byte index = Get(bytes, ref at);
                float spineT = Dequantize(Get16(bytes, ref at), 0f, 1f);
                float angle = DequantizeAngle(Get16(bytes, ref at));
                float offset = Dequantize(Get16(bytes, ref at), PartAttachment.MinSurfaceOffset, PartAttachment.MaxSurfaceOffset);
                var euler = new Vector3(DequantizeAngle(Get16(bytes, ref at)), DequantizeAngle(Get16(bytes, ref at)), DequantizeAngle(Get16(bytes, ref at)));
                float scale = Dequantize(Get16(bytes, ref at), PartAttachment.MinScale, PartAttachment.MaxScale);
                byte flags = Get(bytes, ref at);
                Color32 color = GetRgb(bytes, ref at);
                CatalogPart part = index < PartCatalog.All.Length ? PartCatalog.All[index] : null;
                if (part == null || part.Slot == PartSlot.Coloration)
                {
                    dropped++;
                    continue;
                }
                var attachment = new PartAttachment(part.Id, spineT, angle, (flags & FlagMirrored) != 0, offset, euler, scale)
                {
                    Color = color,
                    UseCustomColor = (flags & FlagCustomColor) != 0,
                };
                result.AddAttachment(attachment);
            }
            result.Sanitize();
            if (dropped > 0) problem = "dropped " + dropped + " unknown part" + (dropped == 1 ? "" : "s");
            blueprint = result;
            return true;
        }

        /// <summary>
        /// Host side: the payload to replicate for a bug of <paramref name="species"/>. A good request comes back
        /// re-encoded from its sanitized blueprint (so every machine draws exactly what the host checked); empty text
        /// stays empty; anything refused, or a creature of another species, becomes empty (the default model) with the
        /// reason in <paramref name="problem"/>.
        /// </summary>
        public static string Validate(string payload, SpeciesId species, out string problem)
        {
            problem = "";
            if (string.IsNullOrEmpty(payload)) return "";
            if (!TryDecode(payload, out CreatureBlueprint blueprint, out problem)) return "";
            if (blueprint.Species != species)
            {
                problem = "a " + blueprint.Species + " creature cannot be worn by a " + species;
                return "";
            }
            string note = problem;
            if (!TryEncode(blueprint, out string canonical, out problem)) return "";
            problem = note;
            return canonical;
        }

        private static int IndexOf(string partId)
        {
            if (string.IsNullOrEmpty(partId)) return -1;
            for (int i = 0; i < PartCatalog.All.Length && i < NoPattern; i++)
                if (PartCatalog.All[i].Id == partId) return i;
            return -1;
        }

        private static ushort Fingerprint()
        {
            uint hash = 2166136261;
            for (int i = 0; i < PartCatalog.All.Length; i++)
            {
                string id = PartCatalog.All[i].Id + "/" + (int)PartCatalog.All[i].Slot + ";";
                for (int c = 0; c < id.Length; c++)
                {
                    hash ^= id[c];
                    hash *= 16777619;
                }
            }
            return (ushort)(hash ^ (hash >> 16));
        }

        private static ushort Quantize(float value, float min, float max)
        {
            float t = float.IsNaN(value) ? 0f : Mathf.Clamp01((value - min) / (max - min));
            return (ushort)Mathf.RoundToInt(t * ushort.MaxValue);
        }

        private static float Dequantize(ushort q, float min, float max) => min + (max - min) * (q / (float)ushort.MaxValue);

        private static ushort QuantizeAngle(float degrees)
        {
            float wrapped = float.IsNaN(degrees) || float.IsInfinity(degrees) ? 0f : Mathf.Repeat(degrees, 360f);
            return (ushort)(Mathf.RoundToInt(wrapped / 360f * 65536f) & 0xFFFF);
        }

        private static float DequantizeAngle(ushort q) => q * (360f / 65536f);

        private static ushort QuantizeAxis(float value)
        {
            float t = float.IsNaN(value) ? 0f : Mathf.Clamp(value, -BodySpine.MaxExtent, BodySpine.MaxExtent) / BodySpine.MaxExtent;
            return unchecked((ushort)(short)Mathf.RoundToInt(t * short.MaxValue));
        }

        private static float DequantizeAxis(ushort q) => unchecked((short)q) / (float)short.MaxValue * BodySpine.MaxExtent;

        private static void Put(byte[] bytes, ref int at, byte value) => bytes[at++] = value;

        private static void Put16(byte[] bytes, ref int at, ushort value)
        {
            bytes[at++] = (byte)value;
            bytes[at++] = (byte)(value >> 8);
        }

        private static void PutRgb(byte[] bytes, ref int at, Color32 c)
        {
            bytes[at++] = c.r;
            bytes[at++] = c.g;
            bytes[at++] = c.b;
        }

        private static byte Get(byte[] bytes, ref int at) => bytes[at++];

        private static ushort Get16(byte[] bytes, ref int at)
        {
            int value = bytes[at] | (bytes[at + 1] << 8);
            at += 2;
            return (ushort)value;
        }

        private static Color32 GetRgb(byte[] bytes, ref int at)
        {
            var c = new Color32(bytes[at], bytes[at + 1], bytes[at + 2], 255);
            at += 3;
            return c;
        }
    }
}
