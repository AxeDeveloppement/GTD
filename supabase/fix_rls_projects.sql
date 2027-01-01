-- ============================================================================
-- CORRECTIF RLS — table projects (à exécuter dans l'éditeur SQL Supabase)
--
-- À NE LANCER QU'APRÈS avoir vu le résultat de diagnostic_rls_projects.sql.
-- Ce script aligne DÉFINITIVEMENT les politiques d'écriture (INSERT/UPDATE/
-- DELETE) des tables GTD sur la forme canonique « owner_id = auth.uid() »,
-- en supprimant toute politique résiduelle dépendante de public.allowed_users
-- (qui provoque le 42501 sur projects alors que tasks fonctionne).
--
-- Idempotent : peut être rejoué sans risque. Ne touche pas aux politiques de
-- LECTURE démo (tasks_demo_read / projects_demo_read / contexts_demo_read).
-- ============================================================================

-- ---------- PROJECTS -------------------------------------------------------
drop policy if exists "projects_insert" on public.projects;
drop policy if exists "projects_update" on public.projects;
drop policy if exists "projects_delete" on public.projects;
-- Variantes possibles de l'ancienne politique allowlist :
drop policy if exists "projects_insert_old" on public.projects;
drop policy if exists "projects_update_old" on public.projects;
drop policy if exists "projects_delete_old" on public.projects;
drop policy if exists "projects_owner" on public.projects;

create policy "projects_insert" on public.projects
    for insert with check (owner_id = auth.uid());
create policy "projects_update" on public.projects
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());
create policy "projects_delete" on public.projects
    for delete using (owner_id = auth.uid());

-- ---------- TASKS (déjà correctes, réalignées par sécurité) -----------------
drop policy if exists "tasks_insert" on public.tasks;
drop policy if exists "tasks_update" on public.tasks;
drop policy if exists "tasks_delete" on public.tasks;
create policy "tasks_insert" on public.tasks
    for insert with check (owner_id = auth.uid());
create policy "tasks_update" on public.tasks
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());
create policy "tasks_delete" on public.tasks
    for delete using (owner_id = auth.uid());

-- ---------- CONTEXTS --------------------------------------------------------
drop policy if exists "contexts_insert" on public.contexts;
drop policy if exists "contexts_update" on public.contexts;
drop policy if exists "contexts_delete" on public.contexts;
create policy "contexts_insert" on public.contexts
    for insert with check (owner_id = auth.uid());
create policy "contexts_update" on public.contexts
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());
create policy "contexts_delete" on public.contexts
    for delete using (owner_id = auth.uid());

-- ---------- VÉRIFICATION POST-EXECUTION ------------------------------------
-- Doit afficher, pour projects/tasks/contexts, des politiques INSERT/UPDATE/
-- DELETE dont with_check/qual ne référence PLUS public.allowed_users.
select tablename, policyname, cmd, qual, with_check
from pg_policies
where schemaname = 'public'
  and tablename in ('projects', 'tasks', 'contexts')
  and cmd in ('INSERT', 'UPDATE', 'DELETE')
order by tablename, cmd;