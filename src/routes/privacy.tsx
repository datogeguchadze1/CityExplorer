import { createFileRoute, Link } from "@tanstack/react-router";
import { AppShell } from "@/components/AppShell";

export const Route = createFileRoute("/privacy")({
  head: () => ({ meta: [{ title: "Privacy: Lantern" }] }),
  component: PrivacyPage,
});

const h2 = "mt-6 font-display text-lg font-semibold";
const p = "mt-2 text-[15px] leading-relaxed text-muted-foreground";

function PrivacyPage() {
  return (
    <AppShell title="Privacy">
      <p className="rounded-2xl border border-medium/50 bg-medium/10 p-3.5 text-sm">
        Draft for the closed beta. It describes what the app really does today, but it has not been
        reviewed by a lawyer yet.
      </p>

      <h2 className={h2}>Who we are</h2>
      <p className={p}>
        Lantern is a game that sends you to real places in Tbilisi. It is run by its owner as a
        small closed beta. Questions or requests: [contact email to be added].
      </p>

      <h2 className={h2}>What we collect</h2>
      <ul className={`${p} list-disc space-y-1.5 pl-5`}>
        <li>
          <b>Account:</b> your email address and a hash of your password (we never store the
          password itself). If you use Google sign-in we receive your email address from Google.
        </li>
        <li>
          <b>Profile:</b> your nickname (shown on the public ranking), city, points, streak and
          kilometres.
        </li>
        <li>
          <b>When you submit a quest:</b> your proof photo, your optional selfie, and where your
          phone said you were (latitude, longitude and accuracy) at that moment. We do not track
          your location at any other time. The app uses your position to pick today&apos;s quests,
          but that position is not stored.
        </li>
        <li>
          <b>Technical:</b> a session cookie (see below) and ordinary server logs (IP address, time,
          the page requested).
        </li>
      </ul>

      <h2 className={h2}>Why, and who helps us</h2>
      <ul className={`${p} list-disc space-y-1.5 pl-5`}>
        <li>
          To run the game: choose quests, check you were at the place, award points and show the
          ranking.
        </li>
        <li>
          <b>Photo check:</b> your proof photo (stripped of its hidden metadata, and resized) is
          sent to Anthropic&apos;s Claude API to judge whether it shows the place. Your selfie, if
          you add one, is sent with it. Only the picture and the place name are sent, not your name
          or email.
        </li>
        <li>
          <b>Email:</b> confirmation and password-reset messages are sent through Brevo.
        </li>
        <li>
          <b>Maps:</b> the map is drawn from OpenStreetMap data served by OpenFreeMap, so your
          browser contacts them (and they see your IP address) when the map loads.
        </li>
      </ul>
      <p className={p}>We do not sell your data, show ads or use analytics.</p>

      <h2 className={h2}>How long we keep it</h2>
      <p className={p}>
        Photos, selfies and the exact positions you submitted are deleted automatically 90 days
        after you submit them. Your points, streak and ranking stay as long as you have an account.
        When you delete your account, everything about you is deleted at once, including any photos
        still stored.
      </p>

      <h2 className={h2}>Cookies</h2>
      <p className={p}>
        We use one cookie, <code>lantern.rt</code>, that keeps you signed in. It is strictly
        necessary, so there is nothing to accept. It cannot be read by scripts on the page and is
        only sent to our sign-in endpoints. Signing out removes it.
      </p>

      <h2 className={h2}>Your rights</h2>
      <p className={p}>
        In{" "}
        <Link to="/profile" className="font-semibold text-primary underline">
          Profile
        </Link>{" "}
        you can download everything we hold about you and delete your account yourself. You can also
        write to us to correct your data or to object to how it is used. Your nickname is the only
        thing other players can see about you.
      </p>

      <h2 className={h2}>Age</h2>
      <p className={p}>Lantern is for people aged 16 and over.</p>

      <h2 className={h2}>Changes</h2>
      <p className={p}>If this changes in a meaningful way we will tell you in the app.</p>
    </AppShell>
  );
}
