-- ============================================================================
-- Migration : Champ "résultat désirable" (outcome) sur les projets GTD
--
-- Objectif :
--   David Allen insiste : chaque projet doit avoir un résultat clair et
--   descriptif (ex: "Avoir un site web professionnel en ligne", pas juste
--   "Site web"). Ce champ permet de rappeler l'objectif final quand on
--   travaille sur les tâches du projet.
--
-- Idempotent : peut être rejouée sans risque.
-- ============================================================================

-- 1. Ajout de la colonne -----------------------------------------------------
alter table public.projects
    add column if not exists outcome text default '';

comment on column public.projects.outcome is 'Résultat désirable GTD : description claire de la fin du projet.';

-- 2. Backfill (optionnel) ----------------------------------------------------
-- Extraire le résultat des descriptions existantes si elles commencent par "Résultat:"
update public.projects
set outcome = substring(description from '^\s*r[ée]sultat\s*:\s*(.+)$')
where outcome = ''
  and description ilike 'r%sultat:%';