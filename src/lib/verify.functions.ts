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

function extractJson(text: string): Record<string, unknown> | null {
  const start = text.indexOf("{");
  const end = text.lastIndexOf("}");
  if (start < 0 || end <= start) return null;
  try {
    return JSON.parse(text.slice(start, end + 1)) as Record<string, unknown>;
  } catch {
    return null;
  }
}

const SYSTEM = `You review user-submitted proof photos for a real-world city quest game in Tbilisi, Georgia.
You get a quest description, a proof photo, and sometimes a selfie taken at the same moment.
Judge whether the proof looks like a genuine, freshly taken on-location photo.

Look for: screenshots of other screens, photos of a monitor/phone, stock or professional imagery,
watermarks, obvious AI generation artifacts, heavy editing, indoor shots for outdoor quests,
mismatch with the quest subject, and whether the selfie plausibly shows a real person in the same place.

Answer ONLY with JSON:
{"status":"approved"|"review"|"rejected","confidence":0-100,"summary":"one short sentence","reasons":["..."],"flags":["screenshot"|"stock_image"|"ai_generated"|"duplicate"|"subject_mismatch"|"no_location"|"no_selfie"|"edited"]}
Use "review" when unsure. Keep reasons short (max 3), written in English.`;

export const verifyQuestPhoto = createServerFn({ method: "POST" })
  .inputValidator(parseInput)
  .handler(async ({ data }): Promise<VerifyVerdict> => {
    const apiKey = process.env["LOVABLE_API_KEY"];
    if (!apiKey) throw new Error("Missing LOVABLE_API_KEY");

    const content: unknown[] = [
      {
        type: "text",
        text: [
          `Quest: ${data.questTitle}`,
          `Hint: ${data.questHint}`,
          `Place: ${data.questPlace}`,
          `Device location shared: ${data.hasLocation ? "yes" : "no"}`,
          `Client-side image fingerprint matches an earlier submission: ${
            data.duplicateHint ? "yes" : "no"
          }`,
          data.selfie ? "A selfie is attached as the second image." : "No selfie was attached.",
        ].join("\n"),
      },
      { type: "image_url", image_url: { url: data.photo } },
    ];
    if (data.selfie) content.push({ type: "image_url", image_url: { url: data.selfie } });

    const res = await fetch("https://ai.gateway.lovable.dev/v1/chat/completions", {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "Lovable-API-Key": apiKey,
        "X-Lovable-AIG-SDK": "fetch",
      },
      body: JSON.stringify({
        model: "google/gemini-3.8-flash",
        messages: [
          { role: "system", content: SYSTEM },
          { role: "user", content },
        ],
      }),
    });

    if (!res.ok) {
      const body = await res.text();
      if (res.status === 429) throw new Error("RATE_LIMIT");
      if (res.status === 402 || res.status === 403) throw new Error("AI_UNAVAILABLE");
      throw new Error(`AI verification failed (${res.status}): ${body.slice(0, 200)}`);
    }

    const payload = (await res.json()) as {
      choices?: Array<{ message?: { content?: string } }>;
    };
    const text = payload.choices?.[0]?.message?.content ?? "";
    const parsed = extractJson(text);

    const status =
      parsed?.["status"] === "approved" || parsed?.["status"] === "rejected"
        ? (parsed["status"] as "approved" | "rejected")
        : "review";
    const flags = Array.isArray(parsed?.["flags"])
      ? (parsed["flags"] as unknown[]).map(String).slice(0, 6)
      : [];
    if (data.duplicateHint && !flags.includes("duplicate")) flags.push("duplicate");
    if (!data.hasLocation && !flags.includes("no_location")) flags.push("no_location");

    return {
      status: data.duplicateHint && status === "approved" ? "review" : status,
      confidence: Number(parsed?.["confidence"] ?? 50) || 50,
      summary: String(parsed?.["summary"] ?? (text.slice(0, 160) || "No summary")),
      reasons: Array.isArray(parsed?.["reasons"])
        ? (parsed["reasons"] as unknown[]).map(String).slice(0, 3)
        : [],
      flags,
    };
  });
