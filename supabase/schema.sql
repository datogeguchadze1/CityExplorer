-- Full schema for a fresh Supabase project.
-- Run this once in the Supabase dashboard: SQL Editor -> New query.
-- (An existing database only needs supabase/migrate-leaderboard.sql.)

create table if not exists public.profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  display_name text,
  nickname text,
  district_id text not null default 'tbilisi', -- holds the player's city id
  points int not null default 0,
  streak int not null default 0,
  km numeric not null default 0,
  days int[] not null default '{}',
  unlocked text[] not null default '{}',
  onboarded boolean not null default false,
  created_at timestamptz not null default now(),
  constraint profiles_nickname_len check (nickname is null or char_length(nickname) between 3 and 20)
);

create unique index if not exists profiles_nickname_key
  on public.profiles (lower(nickname)) where nickname is not null;

create table if not exists public.completions (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  quest_id text not null,
  points int not null,
  completed_at timestamptz not null default now(),
  unique (user_id, quest_id)
);

alter table public.profiles enable row level security;
alter table public.completions enable row level security;

-- Profiles are private: each player reads and writes only their own row.
-- The public ranking goes through the "leaderboard" view below.
drop policy if exists "profiles read own" on public.profiles;
drop policy if exists "profiles insert own" on public.profiles;
drop policy if exists "profiles update own" on public.profiles;
create policy "profiles read own" on public.profiles for select using (auth.uid() = id);
create policy "profiles insert own" on public.profiles for insert with check (auth.uid() = id);
create policy "profiles update own" on public.profiles for update using (auth.uid() = id);

drop policy if exists "completions read own" on public.completions;
drop policy if exists "completions insert own" on public.completions;
create policy "completions read own" on public.completions for select using (auth.uid() = user_id);
create policy "completions insert own" on public.completions for insert with check (auth.uid() = user_id);

-- Create a profile row automatically when a user signs up.
create or replace function public.handle_new_user() returns trigger
language plpgsql security definer set search_path = public as $$
begin
  insert into public.profiles (id) values (new.id) on conflict (id) do nothing;
  return new;
end $$;

drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created after insert on auth.users
  for each row execute function public.handle_new_user();

-- Public ranking: only nickname, city, points and streak, only for players who chose a nickname.
create or replace view public.leaderboard as
  select nickname, district_id as city_id, points, streak
  from public.profiles
  where nickname is not null and points > 0;

grant select on public.leaderboard to anon, authenticated;
