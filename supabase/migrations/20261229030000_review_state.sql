-- ============================================================================
-- Migration : Persistance SERVEUR de l'état de la revue hebdomadaire (MAJ-03)
--
-- Objectif :
--   Remplacer la persistance localStorage (par appareil/navigateur) par une
--   table unique par utilisateur en base :
--     - done_at        : horodatage UTC du clic « Switcher la revue cette semaine »
--     - steps_done     : tableau booléen des étapes cochées (ordre fixe de l'UI)
--     - week_start     : lundi de la semaine de revue (sert à l'auto-reset hebdo)
--   Chaque utilisateur ne voit/modifie QUE sa propre ligne (RLS owner_id = auth.uid()).
--
-- Idempotent : peut être rejouée sans risque.
-- ============================================================================

-- 1. Table ----------------------------------------------------------------------------
create table if not exists public.review_state (
    owner_id   uuid primary key,
    done_at    timestamptz,
    steps_done boolean[] not null default '{}',
    week_start date not null default (current_date - ((extract(isodow from current_date)::int - 1)::int * interval '1 day'))::date,
    updated_at timestamptz not null default now()
);

comment on table public.review_state is 'État de la revue hebdomadaire GTD par utilisateur (MAJ-03). Une ligne = un utilisateur.';
comment on column public.review_state.done_at is 'UTC du moment où la revue a été marquée faite (null = jamais / reset).';
comment on column public.review_state.steps_done is 'Tableau booléen : chaque étape de la revue cochée (ordre de WeeklyReview.razor).';
comment on column public.review_state.week_start is 'Lundi de la semaine ISO de la revue ; utilisé pour le reset automatique.';

-- 2. RLS ------------------------------------------------------------------------------
alter table public.review_state enable row level security;

drop policy if exists "review_state_select" on public.review_state;
create policy "review_state_select" on public.review_state
    for select
    using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "review_state_insert" on public.review_state;
create policy "review_state_insert" on public.review_state
    for insert with check (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "review_state_update" on public.review_state;
create policy "review_state_update" on public.review_state
    for update using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    ) with check (
        owner_id = auth.uid()
    );

drop policy if exists "review_state_delete" on public.review_state;
create policy "review_state_delete" on public.review_state
    for delete using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

-- Compte démo (sans JWT) : lecture seule de sa propre ligne, comme les tâches démo.
drop policy if exists "review_state_demo_read" on public.review_state;
create policy "review_state_demo_read" on public.review_state
    for select
    using (owner_id = '00000000-0000-0000-0000-000000000001'::uuid);

insert into public.review_state (owner_id)
values ('00000000-0000-0000-0000-000000000001')
on conflict (owner_id) do nothing;