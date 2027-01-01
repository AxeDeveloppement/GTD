-- ============================================================================
-- Migration : OUVERTURE DE L'APP À TOUTES LES INSCRIPTIONS (2027-01-01)
--
-- Contexte :
--   L'app GTD est devenue une vitrine publique avec vraie authentification
--   (Google + Microsoft). Les politiques RLS héritées de « l'option B »
--   exigeaient en plus de owner_id = auth.uid() que l'email de l'utilisateur
--   figure dans public.allowed_users (liste blanche de 2 emails historiques).
--   Conséquence : tout nouvel utilisateur connecté (ex. compte Microsoft
--   personnel) reçoit « 42501 new row violates row-level security policy »
--   dès qu'il crée un projet ou une tâche.
--
-- Décision (validée par l'utilisateur) :
--   Ouvrir l'app à tous. Le garde-fou unique devient owner_id = auth.uid() :
--   chaque utilisateur ne voit/modifie QUE SES propres données. C'est le
--   modèle standard Supabase, suffisant pour une app multi-utilisateurs
--   publique. La table public.allowed_users est conservée mais devient
--   inutile (documentée ici ; on la laissera en place, inoffensive).
--
-- Idempotent : peut être rejouée sans risque.
-- ============================================================================

-- Tasks ----------------------------------------------------------------------------
drop policy if exists "tasks_insert" on public.tasks;
create policy "tasks_insert" on public.tasks
    for insert with check (owner_id = auth.uid());

drop policy if exists "tasks_select" on public.tasks;
create policy "tasks_select" on public.tasks
    for select using (owner_id = auth.uid());

drop policy if exists "tasks_update" on public.tasks;
create policy "tasks_update" on public.tasks
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());

drop policy if exists "tasks_delete" on public.tasks;
create policy "tasks_delete" on public.tasks
    for delete using (owner_id = auth.uid());

-- Projects ------------------------------------------------------------------------
drop policy if exists "projects_insert" on public.projects;
create policy "projects_insert" on public.projects
    for insert with check (owner_id = auth.uid());

drop policy if exists "projects_select" on public.projects;
create policy "projects_select" on public.projects
    for select using (owner_id = auth.uid());

drop policy if exists "projects_update" on public.projects;
create policy "projects_update" on public.projects
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());

drop policy if exists "projects_delete" on public.projects;
create policy "projects_delete" on public.projects
    for delete using (owner_id = auth.uid());

-- Contexts ------------------------------------------------------------------------
drop policy if exists "contexts_insert" on public.contexts;
create policy "contexts_insert" on public.contexts
    for insert with check (owner_id = auth.uid());

drop policy if exists "contexts_select" on public.contexts;
create policy "contexts_select" on public.contexts
    for select using (owner_id = auth.uid());

drop policy if exists "contexts_update" on public.contexts;
create policy "contexts_update" on public.contexts
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());

drop policy if exists "contexts_delete" on public.contexts;
create policy "contexts_delete" on public.contexts
    for delete using (owner_id = auth.uid());

-- Review state ---------------------------------------------------------------------
drop policy if exists "review_state_select" on public.review_state;
create policy "review_state_select" on public.review_state
    for select using (owner_id = auth.uid());

drop policy if exists "review_state_insert" on public.review_state;
create policy "review_state_insert" on public.review_state
    for insert with check (owner_id = auth.uid());

drop policy if exists "review_state_update" on public.review_state;
create policy "review_state_update" on public.review_state
    for update using (owner_id = auth.uid())
    with check (owner_id = auth.uid());

drop policy if exists "review_state_delete" on public.review_state;
create policy "review_state_delete" on public.review_state
    for delete using (owner_id = auth.uid());

-- Note : la table public.allowed_users n'est plus référencée par aucune
-- politique. Elle est laissée en place (drop optionnel ultérieur si voulu).