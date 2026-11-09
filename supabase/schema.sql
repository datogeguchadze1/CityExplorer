-- Run this once in the Supabase dashboard: SQL Editor -> New query.

create table if not exists public.profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  display_name text,
  district_id text not null default 'tbilisi', -- holds the player's city id
  points int not null default 0,
  streak int not null default 0,
  km numeric not null default 0,
  days int[] not null default '{}',
  unlocked text[] not null default '{}',
  onboarded boolean not null default false,
  created_at timestamptz not null default now()
);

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

-- Profiles are readable by everyone (leaderboard), writable only by the owner.
create policy "profiles readable" on public.profiles for select using (true);
create policy "profiles insert own" on public.profiles for insert with check (auth.uid() = id);
create policy "profiles update own" on public.profiles for update using (auth.uid() = id);

create policy "completions read own" on public.completions for select using (auth.uid() = user_id);
create policy "completions insert own" on public.completions for insert with check (auth.uid() = user_id);

-- Create a profile row automatically when a user signs up.
create or replace function public.handle_new_user() returns trigger
language plpgsql security definer set search_path = public as $$
begin
  insert into public.profiles (id, display_name)
  values (new.id, coalesce(new.raw_user_meta_data->>'full_name', split_part(new.email, '@', 1)));
  return new;
end $$;

drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created after insert on auth.users
  for each row execute function public.handle_new_user();
