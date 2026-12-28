-- ============================================================================
-- Migration 001 : Sécurité RLS + allowlist d'utilisateurs (option B)
--
-- Objectif :
--   1. Créer une table d'emails autorisés (allowlist)
--   2. Ajouter owner_id (uuid) aux tables tasks, projects, contexts
--   3. Backfill des données existantes (owner_username -> owner_id)
--   4. Activer la Row Level Security et créer les politiques par utilisateur
--   5. Supprimer la colonne owner_username
--
-- ⚠️ AVANT D'EXÉCUTER :
--   - Faire un backup/export SQL du projet Supabase
--   - Vérifier que les comptes Google des utilisateurs existent dans auth.users
--     (colonne email = 'axel.developpement@gmail.com' / 'depeyrelaurence3001@gmail.com')
--   - Exécuter dans l'éditeur SQL Supabase, une seule fois
-- ============================================================================

-- ----------------------------------------------------------------------------
-- 1. Table d'emails autorisés
-- ----------------------------------------------------------------------------
create table if not exists public.allowed_users (
    email text primary key
);

alter table public.allowed_users enable row level security;

-- Un utilisateur authentifié peut seulement savoir s'il est autorisé (pas lire la table entière)
drop policy if exists "allowed_users_self_read" on public.allowed_users;
create policy "allowed_users_self_read" on public.allowed_users
    for select
    using (email = (auth.jwt() ->> 'email'));

insert into public.allowed_users (email)
values ('axel.developpement@gmail.com'),
       ('depeyrelaurence3001@gmail.com')
on conflict (email) do nothing;

-- ----------------------------------------------------------------------------
-- 2. Ajout de owner_id aux tables métier
-- ----------------------------------------------------------------------------
alter table public.tasks    add column if not exists owner_id uuid;
alter table public.projects add column if not exists owner_id uuid;
alter table public.contexts add column if not exists owner_id uuid;

-- ----------------------------------------------------------------------------
-- 3. Backfill : associée owner_username -> email -> auth.users.id
--    (le mapping historique est : 'Axel' = axel.developpement@gmail.com,
--     'Dounette' = depeyrelaurence3001@gmail.com)
-- ----------------------------------------------------------------------------
update public.tasks t
set owner_id = au.id
from auth.users au
where t.owner_username = 'Axel'    and au.email = 'axel.developpement@gmail.com'
   or t.owner_username = 'Dounette' and au.email = 'depeyrelaurence3001@gmail.com';

update public.projects p
set owner_id = au.id
from auth.users au
where p.owner_username = 'Axel'    and au.email = 'axel.developpement@gmail.com'
   or p.owner_username = 'Dounette' and au.email = 'depeyrelaurence3001@gmail.com';

update public.contexts c
set owner_id = au.id
from auth.users au
where c.owner_username = 'Axel'    and au.email = 'axel.developpement@gmail.com'
   or c.owner_username = 'Dounette' and au.email = 'depeyrelaurence3001@gmail.com';

-- ----------------------------------------------------------------------------
-- 4. Activation RLS + politiques (allowlist + owner_id = auth.uid())
-- ----------------------------------------------------------------------------
alter table public.tasks    enable row level security;
alter table public.projects enable row level security;
alter table public.contexts enable row level security;

-- Tâches ----------------------------------------------------------------------
drop policy if exists "tasks_select" on public.tasks;
create policy "tasks_select" on public.tasks
    for select
    using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "tasks_insert" on public.tasks;
create policy "tasks_insert" on public.tasks
    for insert with check (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "tasks_update" on public.tasks;
create policy "tasks_update" on public.tasks
    for update using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    ) with check (
        owner_id = auth.uid()
    );

drop policy if exists "tasks_delete" on public.tasks;
create policy "tasks_delete" on public.tasks
    for delete using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

-- Projets ----------------------------------------------------------------------
drop policy if exists "projects_select" on public.projects;
create policy "projects_select" on public.projects
    for select
    using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "projects_insert" on public.projects;
create policy "projects_insert" on public.projects
    for insert with check (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "projects_update" on public.projects;
create policy "projects_update" on public.projects
    for update using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    ) with check (
        owner_id = auth.uid()
    );

drop policy if exists "projects_delete" on public.projects;
create policy "projects_delete" on public.projects
    for delete using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

-- Contextes --------------------------------------------------------------------
drop policy if exists "contexts_select" on public.contexts;
create policy "contexts_select" on public.contexts
    for select
    using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "contexts_insert" on public.contexts;
create policy "contexts_insert" on public.contexts
    for insert with check (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

drop policy if exists "contexts_update" on public.contexts;
create policy "contexts_update" on public.contexts
    for update using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    ) with check (
        owner_id = auth.uid()
    );

drop policy if exists "contexts_delete" on public.contexts;
create policy "contexts_delete" on public.contexts
    for delete using (
        owner_id = auth.uid()
        and exists (select 1 from public.allowed_users a where a.email = auth.jwt() ->> 'email')
    );

-- ----------------------------------------------------------------------------
-- 5. Suppression de l'ancienne colonne owner_username
--    (décommenter après vérification que l'app fonctionne avec owner_id)
-- ----------------------------------------------------------------------------
-- alter table public.tasks    drop column if exists owner_username;
-- alter table public.projects drop column if exists owner_username;
-- alter table public.contexts drop column if exists owner_username;

-- Index pour accélérer les politiques
create index if not exists idx_tasks_owner_id    on public.tasks (owner_id);
create index if not exists idx_projects_owner_id on public.projects (owner_id);
create index if not exists idx_contexts_owner_id on public.contexts (owner_id);