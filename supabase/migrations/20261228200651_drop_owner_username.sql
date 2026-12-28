-- ----------------------------------------------------------------------------
-- Suppression définitive de l'ancienne colonne owner_username
--
-- La migration 20261228190722_rls_owner.sql avait prévu cette suppression
-- (section 5, lignes commentées) en attendant de vérifier que l'app
-- fonctionne correctement avec owner_id + RLS.
--
-- ⚠️ Prérequis : backup récent de la base (dump SQL) avant exécution,
-- car la suppression de la colonne est irréversible.
-- ----------------------------------------------------------------------------

alter table public.tasks    drop column if exists owner_username;
alter table public.projects drop column if exists owner_username;
alter table public.contexts drop column if exists owner_username;