// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using HarmonyLib;

namespace EchoWeaverAP.Patches;

internal static class Extensions
{
    public static CodeInstruction WithBlocksAndLabelsFrom(this CodeInstruction dst, CodeInstruction src)
    {
        return dst.WithBlocks(src.ExtractBlocks()).WithLabels(src.ExtractLabels());
    }

    public static string StripClone(this string s)
    {
        if (s.EndsWith(" (Clone)")) return s[..^8];
        if (s.EndsWith("(Clone)")) return s[..^7];
        return s;
    }
}
