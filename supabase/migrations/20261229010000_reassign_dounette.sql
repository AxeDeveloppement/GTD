-- ============================================================================
-- Réassignation des éléments de Dounette (depeyrelaurence3001@gmail.com).
--
-- Contexte : Dounette ne s'est jamais connectée par Google → son compte
-- n'existe pas dans auth.users → aucun UUID owner_id vers lequel réassigner
-- ses éléments. Ils sont pour l'instant sous le compte d'Axel.
--
-- Cette migration est IDEMPOTENTE et sans effet tant que Dounette n'a pas de
-- compte dans auth.users. Elle doit être ré-exécutée APRÈS sa première
-- connexion Google (le trigger Supabase crée alors sa ligne dans auth.users).
--
-- Éléments concernés (validés par l'utilisateur le 2026-12-29) :
--   - Projets   : « Finaliser mon site », « Branding 90 ans »,
--                 « Développer mes compétences en graphisme »
--   - Tâches    : toutes celles rattachées à ces projets
--                 (Faire référencement, Travailller le SEO,
--                  Checker abonnement hostinger, Ajouter les derniers tableaux,
--                  Mettre à jour wordpress, Finir ma vidéo,
--                  Suivre cours graphisme)
--                 + « Courses » et « Schemas » (contexte Maison Pujaudran)
-- ============================================================================

do $$
declare
    dounette uuid;
begin
    select id into dounette
    from auth.users
    where email = 'depeyrelaurence3001@gmail.com';

    -- Rien à faire tant que Dounette n'a jamais signé par Google.
    if dounette is null then
        raise notice 'Compte Dounette absent de auth.users : réassignation reportée (ré-exécuter après sa première connexion).';
        return;
    end if;

    -- Projets
    update public.projects
    set owner_id = dounette
    where name in ('Finaliser mon site', 'Branding 90 ans', 'Développer mes compétences en graphisme')
      and owner_id <> dounette;

    -- Tâches rattachées à ces projets
    update public.tasks t
    set owner_id = dounette
    from public.projects p
    where t.project_id = p.id
      and p.name in ('Finaliser mon site', 'Branding 90 ans', 'Développer mes compétences en graphisme')
      and t.owner_id <> dounette;

    -- Tâches « Courses » et « Schemas » (contexte Maison Pujaudran)
    update public.tasks t
    set owner_id = dounette
    from public.contexts c
    where t.context_id = c.id
      and c.name = 'Maison Pujaudran'
      and t.title in ('Courses', 'Schemas')
      and t.owner_id <> dounette;

    raise notice 'Réassignation Dounette (% ) effectuée.', dounette;
end $$;