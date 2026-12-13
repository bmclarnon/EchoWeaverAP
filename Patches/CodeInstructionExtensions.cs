// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using HarmonyLib;

namespace EchoWeaverAP.Patches;

internal static class CodeInstructionExtensions
{
    public static CodeInstruction WithBlocksAndLabelsFrom(this CodeInstruction dst, CodeInstruction src)
    {
        return dst.WithBlocks(src.ExtractBlocks()).WithLabels(src.ExtractLabels());
    }
}
