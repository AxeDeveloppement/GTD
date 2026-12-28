-- ----------------------------------------------------------------------------
-- Backfill des données orphelines (owner_id = NULL)
--
-- Historique : avant la migration RLS, l'app attribuait les données via
-- owner_username. Après bascule sur owner_id, les lignes existantes sont
-- restées orphelines (owner_id NULL) et sont donc invisibles pour tout
-- utilisateur via RLS (owner_id = auth.uid() est faux quand NULL).
--
-- Stratégie : toutes les données existantes appartenaient au couple
-- (app mono-utilitaire/familiale avant l'allowlist). On rattache tout
-- l'historique à axel.developpement@gmail.com, qui devient le propriétaire
-- principal. Les nouveaux inserts prendront owner_id depuis auth.uid().
-- ----------------------------------------------------------------------------

do $$
declare
    v_owner uuid;
begin
    select id into v_owner
    from auth.users
    where email = 'axel.developpement@gmail.com';

    if v_owner is null then
        raise exception 'Utilisateur axel.developpement@gmail.com introuvable dans auth.users';
    end if;

    update public.tasks
        set owner_id = v_owner
      where owner_id is null;

    update public.projects
        set owner_id = v_owner
      where owner_id is null;

    update public.contexts
        set owner_id = v_owner
      where owner_id is null;
end $$;

-- Contrôle : plus aucune ligne orpheline
do $$
declare
    v_orphans int;
begin
    select (select count(*) from public.tasks    where owner_id is null)
         + (select count(*) from public.projects where owner_id is null)
         + (select count(*) from public.contexts where owner_id is null)
      into v_orphans;

    if v_orphans > 0 then
        raise exception 'Il reste % lignes orphelines après backfill', v_orphans;
    end if;
end $$;