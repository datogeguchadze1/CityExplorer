# Lantern

A gamified city-exploration web app for Georgian cities (Tbilisi, Rustavi, Batumi): daily map-based quests at three difficulties, photo proof, streaks, badges and a leaderboard.

## Stack

TanStack Start · React · TypeScript · Tailwind CSS · shadcn/ui · MapLibre · Supabase (auth + database)

## Getting started

```bash
npm install
cp .env.example .env   # then fill in your Supabase values
npm run dev
```

Run `supabase/schema.sql` once in the Supabase SQL editor to create the tables.

## Scripts

`npm run dev` · `npm run build` · `npm run lint` · `npm run format`
