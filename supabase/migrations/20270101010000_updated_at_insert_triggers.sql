-- ============================================================
-- 🐛 Correctif « projets/tâches invisibles sans actualisation »
--
-- RACINE : la migration 20261231000000_sync_updated_at.sql ne
-- créait QUE des triggers BEFORE UPDATE. Le SDK Supabase C#
-- envoie explicitement la colonne updated_at avec la valeur du
-- modèle (DateTime.MinValue = 0001-01-01 par défaut), ce qui
-- court-circuite le DEFAULT now() de la colonne.
-- → Les nouvelles lignes étaient insérées avec updated_at =
--   0001-01-01, donc EXCLUES de la sync incrémentale
--   (WHERE updated_at > lastSync) → invisibles sans F5.
--
-- Double protection :
--   1. Trigger BEFORE INSERT qui force updated_at = now(),
--      même si le client envoie une valeur absurde.
--   2. Backfill des lignes déjà insérées avec un timestamp
--      avant l'an 2000 (données de test existantes).
-- ============================================================

-- 1) Triggers BEFORE INSERT (réutilisent la fonction set_updated_at())
drop trigger if exists tasks_set_updated_at_insert on public.tasks;
create trigger tasks_set_updated_at_insert
    before insert on public.tasks
    for each row
    execute function public.set_updated_at();

drop trigger if exists projects_set_updated_at_insert on public.projects;
create trigger projects_set_updated_at_insert
    before insert on public.projects
    for each row
    execute function public.set_updated_at();

drop trigger if exists contexts_set_updated_at_insert on public.contexts;
create trigger contexts_set_updated_at_insert
    before insert on public.contexts
    for each row
    execute function public.set_updated_at();

-- 2) Backfill : toute ligne dont updated_at est avant l'an 2000
--    est un artefact du bug → on lui rend un horodatage réel.
update public.tasks
   set updated_at = now()
 where updated_at < '2000-01-01'::timestamptz;

update public.projects
   set updated_at = now()
 where updated_at < '2000-01-01'::timestamptz;

update public.contexts
   set updated_at = now()
 where updated_at < '2000-01-01'::timestamptz;