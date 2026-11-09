import { createServerFn } from "@tanstack/react-start";

export type VerifyVerdict = {
  status: "approved" | "review" | "rejected";
  confidence: number;
  summary: string;
  reasons: string[];
  flags: string[];
};

type VerifyInput = {
  questTitle: string;
  questHint: string;
  questPlace: string;
  hasLocation: boolean;
  duplicateHint: boolean;
  photo: string; // data URL
  selfie?: string; // data URL
};

function parseInput(raw: unknown): VerifyInput {
  const d = raw as Partial<VerifyInput> | undefined;
  if (!d || typeof d.photo !== "string" || !d.photo.startsWith("data:image/")) {
    throw new Error("A camera photo is required");
  }
  return {
    questTitle: String(d.questTitle ?? ""),
    questHint: String(d.questHint ?? ""),
    questPlace: String(d.questPlace ?? ""),
    hasLocation: Boolean(d.hasLocation),
    duplicateHint: Boolean(d.duplicateHint),
    photo: d.photo,
    ...(typeof d.selfie === "string" && d.selfie.startsWith("data:image/")
      ? { selfie: d.selfie }
      : {}),
  };
}

export const verifyQuestPhoto = createServerFn({ method: "POST" })
  .inputValidator(parseInput)
  .handler(async ({ data }): Promise<VerifyVerdict> => {
    // Rule-based check (no AI): camera-only photo is enforced client-side,
    // reused photos are rejected, missing location is flagged.
    const flags: string[] = [];
    if (data.duplicateHint) flags.push("duplicate");
    if (!data.hasLocation) flags.push("no_location");
    if (!data.selfie) flags.push("no_selfie");

    if (data.duplicateHint) {
      return {
        status: "rejected",
        confidence: 90,
        summary: "This photo looks like one you already used for another quest.",
        reasons: ["Same image submitted for a different quest"],
        flags,
      };
    }
    return {
      status: "approved",
      confidence: data.hasLocation ? 80 : 60,
      summary: "Photo accepted.",
      reasons: [],
      flags,
    };
  });
