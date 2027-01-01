-- ============================================================================
-- DIAGNOSTIC RLS — table projects (à exécuter dans l'éditeur SQL Supabase)
--
-- Contexte : la création de TÂCHE fonctionne (tasks_insert passe owner_id =
-- auth.uid()), mais la création de PROJET échoue avec « 42501 new row violates
-- row-level security policy for table "projects" » — alors que les deux tables
-- partagent une politique INSERT identique dans la migration
-- 20270101000000_open_signup_owner_only.sql.
--
-- Hypothèse : la politique « projects_insert » active en base n'est PAS celle
-- attendue (owner_id = auth.uid() seul). Soit l'ancienne politique dépendante
-- de la liste blanche public.allowed_users subsiste, soit une politique
-- restrictive supplémentaire existe sur projects.
--
-- Ce script est LECTURE SEULE (aucune modification). Collez-le dans l'éditeur
-- SQL Supabase et renvoyez-moi le résultat des 3 requêtes.
-- ============================================================================

-- 1. Toutes les politiques actives sur projects, tasks et contexts
select
    tablename,
    policyname,
    permissive,
    cmd,
    qual,
    with_check
from pg_policies
where schemaname = 'public'
  and tablename in ('projects', 'tasks', 'contexts')
order by tablename, cmd, policyname;

-- 2. Contraintes (CHECK / NOT NULL) sur les colonnes envoyées à l'INSERT projet
--    (updated_at, status, owner_id, outcome, color) — pour écarter une
--    contrainte de table distincte de la RLS.
select
    conrelid::regclass as table_name,
    conname,
    pg_get_constraintdef(oid) as definition,
    case contype
        when 'c' then 'CHECK'
        when 'n' then 'NOT NULL'
        when 'p' then 'PRIMARY KEY'
        when 'u' then 'UNIQUE'
        else contype::text
    end as type
from pg_constraint
where conrelid in ('public.projects'::regclass, 'public.tasks'::regclass)
order by conrelid::regclass::text, conname;

-- 3. Contenu de la liste blanche (vidiée ou non ?) — lecture en tant que
--    superuser SQL, donc pas de filtrage RLS.
select email from public.allowed_users order by email;