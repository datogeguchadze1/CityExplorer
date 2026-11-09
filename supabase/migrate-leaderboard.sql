-- Run this once in the Supabase dashboard: SQL Editor -> New query -> paste -> Run.
-- It upgrades an existing database for the real leaderboard. Safe to run more than once.

-- 1. Public nickname (3-20 characters, unique ignoring case).
alter table public.profiles add column if not exists nickname text;
alter table public.profiles drop constraint if exists profiles_nickname_len;
alter table public.profiles
  add constraint profiles_nickname_len check (nickname is null or char_length(nickname) between 3 and 20);
create unique index if not exists profiles_nickname_key
  on public.profiles (lower(nickname)) where nickname is not null;

-- 2. Stop keeping names derived from email addresses.
update public.profiles set display_name = null;

create or replace function public.handle_new_user() returns trigger
language plpgsql security definer set search_path = public as $$
begin
  insert into public.profiles (id) values (new.id) on conflict (id) do nothing;
  return new;
end $$;

-- 3. Profiles are now private: each player can read only their own row.
drop policy if exists "profiles readable" on public.profiles;
drop policy if exists "profiles read own" on public.profiles;
create policy "profiles read own" on public.profiles for select using (auth.uid() = id);

-- 4. The ranking reads this public view, which exposes only nickname, city, points and streak,
--    and only for players who chose a nickname and have at least one point.
create or replace view public.leaderboard as
  select nickname, district_id as city_id, points, streak
  from public.profiles
  where nickname is not null and points > 0;

grant select on public.leaderboard to anon, authenticated;
