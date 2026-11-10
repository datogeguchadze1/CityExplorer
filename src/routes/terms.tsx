import { createFileRoute, Link } from "@tanstack/react-router";
import { AppShell } from "@/components/AppShell";

export const Route = createFileRoute("/terms")({
  head: () => ({ meta: [{ title: "Terms: Lantern" }] }),
  component: TermsPage,
});

const h2 = "mt-6 font-display text-lg font-semibold";
const p = "mt-2 text-[15px] leading-relaxed text-muted-foreground";

function TermsPage() {
  return (
    <AppShell title="Terms">
      <p className="rounded-2xl border border-medium/50 bg-medium/10 p-3.5 text-sm">
        Draft for the closed beta. It has not been reviewed by a lawyer yet.
      </p>

      <h2 className={h2}>The beta</h2>
      <p className={p}>
        Lantern is a test version shared with invited people. It can change, break or be reset, and
        points and rankings may be wiped before launch. It is provided as is, with no promise that
        it will always work.
      </p>

      <h2 className={h2}>Stay safe, stay legal</h2>
      <ul className={`${p} list-disc space-y-1.5 pl-5`}>
        <li>
          You play in the real world, at your own risk. Watch the traffic, do not go anywhere that
          is closed, private, dangerous or unsafe, and never trespass for a quest. Skip any quest
          that would make you do that.
        </li>
        <li>Do not use the app while driving or crossing the road.</li>
        <li>
          Quests are suggestions based on public map data. A place may be closed, moved or different
          from the description.
        </li>
      </ul>

      <h2 className={h2}>Fair play</h2>
      <ul className={`${p} list-disc space-y-1.5 pl-5`}>
        <li>
          Take your own photo at the place, at the time you submit it. No reused, copied or edited
          photos.
        </li>
        <li>
          Do not fake your location or use bots or scripts. We may remove points or accounts that
          do.
        </li>
        <li>
          Do not photograph people who have not agreed to it, and do not submit anything unlawful,
          offensive or private. You are responsible for what you upload.
        </li>
        <li>Points, badges and rankings are for fun and have no cash value.</li>
      </ul>

      <h2 className={h2}>Your account</h2>
      <p className={p}>
        Keep your password to yourself. Choose a nickname that is not offensive or someone
        else&apos;s name: it appears on the public ranking. We may remove a nickname or close an
        account that breaks these rules. You can delete your account at any time in{" "}
        <Link to="/profile" className="font-semibold text-primary underline">
          Profile
        </Link>
        .
      </p>

      <h2 className={h2}>Your photos</h2>
      <p className={p}>
        You keep ownership of your photos. By submitting one you let us store it and send it to our
        photo-check service so the game can work (see the{" "}
        <Link to="/privacy" className="font-semibold text-primary underline">
          privacy notice
        </Link>
        ). We do not publish your photos.
      </p>

      <h2 className={h2}>Liability</h2>
      <p className={p}>
        To the extent the law allows, we are not responsible for loss or injury that happens while
        you play. Nothing here limits rights you cannot lose by law.
      </p>

      <h2 className={h2}>Contact</h2>
      <p className={p}>[contact email to be added]</p>
    </AppShell>
  );
}
