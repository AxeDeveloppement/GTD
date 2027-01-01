-- ============================================================================
-- DIAGNOSTIC DÉFINITIF — INSERT projet côté SERVEUR (SQL Editor Supabase)
--
-- Contexte : vos politiques pg_policies sont PARFAITES (owner_id = auth.uid()
-- partout, plus aucune trace de allowed_users dans les politiques). Yet
-- l'INSERT projet échoue avec 42501 « new row violates row-level security
-- policy for table projects » alors que l'INSERT tâche fonctionne.
--
-- Nouvelle hypothèse forte (la meilleure avec les faits) : au moment du clic
-- sur « Enregistrer », la session côté navigateur n'est pas encore complète —
-- les pages ont été chargées pendant la fenêtre OAuth (avant la restauration
-- de session), puis « SaveProject » a utilisé CurrentUserId = null ou un
-- owner_id fantaisiste. Cette hypothesis explique AUSSI le « premier passage
-- ne charge pas, il faut actualiser ».
--
-- Ce script teste CÔTÉ SERVEUR ce que le client enverrait avec VOTRE uid.
-- Il insère une ligne jeton dans public.projects puis la supprime. À exécuter
-- dans l'éditeur SQL (rôle postgres = superuser) : par construction, la RLS
-- est BYPASSÉE en superuser, donc ce script simule le comportement d'un
-- utilisateur dont l'uid correspondrait à owner_id — il valide schéma +
-- contraintes, pas la RLS. Ce qu'il prouve : si l'INSERT serveur échoue, la
-- cause est une contrainte de table, pas la RLS.
-- ============================================================================

-- 0. Votre uid (la même valeur que auth.uid() pour votre compte)
select auth.uid() as mon_uid;

-- 1. Structure exacte de la table projects (colonnes, types, défauts, NOT NULL)
select
    column_name,
    data_type,
    is_nullable,
    column_default
from information_schema.columns
where table_schema = 'public' and table_name = 'projects'
order by ordinal_position;

-- 2. Définition complète de toutes les contraintes (CHECK, NOT NULL, PK...)
select
    conname,
    pg_get_constraintdef(oid) as definition
from pg_constraint
where conrelid = 'public.projects'::regclass
order by conname;

-- 3. TEST D'INSERT JETON avec VOTRE uid — simule exactement ce que fait
--    ProjectService.AddProjectAsync (owner_id = votre uid).
--    Suceès attendu : 1 ligne. Si une erreur survient ici, c'est une
--    contrainte de table (le message d'erreur nommera la contrainte).
insert into public.projects (id, name, description, outcome, color, owner_id, status)
values (gen_random_uuid(), 'TEST JETON RLS', 'Ligne jeton créée par diagnostic_projects_insert.sql', 'test', '#4f46e5', auth.uid(), 0)
returning id, name, owner_id;

-- 4. Nettoyage du jeton
delete from public.projects
where name = 'TEST JETON RLS';

-- 5. RLS active sur projects ? (deveut être true)
select relname, relrowsecurity, relforcerowsecurity
from pg_class
where oid = 'public.projects'::regclass;