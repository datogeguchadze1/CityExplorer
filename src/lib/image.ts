/** Browser helper: shrink a camera capture before it is uploaded (phone photos can be several MB). */

async function loadImage(file: File): Promise<HTMLImageElement> {
  const url = URL.createObjectURL(file);
  try {
    const img = new Image();
    await new Promise<void>((resolve, reject) => {
      img.onload = () => resolve();
      img.onerror = () => reject(new Error("Could not read image"));
      img.src = url;
    });
    return img;
  } finally {
    setTimeout(() => URL.revokeObjectURL(url), 5000);
  }
}

export type Shot = {
  /** What gets uploaded. */
  blob: Blob;
  /** For showing the picture in the app; call URL.revokeObjectURL when done. */
  previewUrl: string;
};

/** Downscales to at most `maxSide` pixels on the long side and re-encodes as JPEG. The server shrinks and cleans it again. */
export async function prepareImage(file: File, maxSide = 1600): Promise<Shot> {
  const img = await loadImage(file);
  const scale = Math.min(1, maxSide / Math.max(img.width, img.height));
  const w = Math.max(1, Math.round(img.width * scale));
  const h = Math.max(1, Math.round(img.height * scale));
  const canvas = document.createElement("canvas");
  canvas.width = w;
  canvas.height = h;
  canvas.getContext("2d")!.drawImage(img, 0, 0, w, h);
  const blob = await new Promise<Blob>((resolve, reject) =>
    canvas.toBlob(
      (b) => (b ? resolve(b) : reject(new Error("Could not encode image"))),
      "image/jpeg",
      0.85,
    ),
  );
  return { blob, previewUrl: URL.createObjectURL(blob) };
}
