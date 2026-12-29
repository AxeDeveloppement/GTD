-- ============================================================================
-- Champ dédié "waiting_for" sur la table tasks.
--
-- Avant : la destination du wizard Inbox ("En attente de qui ?") était
-- concaténée dans la colonne note, ce qui la polluait et la rendait
-- inexploitable pour des filtres ou affichages dédiés.
--
-- Cette migration :
--   1. Ajoute la colonne nullable waiting_for (text).
--   2. Extrait rétroactivement les valeurs des notes existantes au format
--      "En attente de : <valeur>" (début ou fin de note) vers waiting_for,
--      puis retire ce fragment des notes.
-- ============================================================================

alter table public.tasks
    add column if not exists waiting_for text;

-- Backfill idempotent : ne traite que les notes contenant le marqueur.
update public.tasks
set
    waiting_for = coalesce(
        nullif(
            trim(
                regexp_replace(note, '^[^\n]*?En attente de :\s*', '')
            ),
            ''
        ),
        nullif(
            trim(
                regexp_replace(note, '\n?En attente de :\s*[^\n]*$', '')
            ),
            ''
        )
    ),
    note = trim(
        regexp_replace(
            regexp_replace(note, '\n?En attente de :\s*[^\n]*$', ''),
            '^[^\n]*?En attente de :\s*', ''
        )
    )
where note like '%En attente de :%';

comment on column public.tasks.waiting_for is
    'GTD : personne/de quoi la tâche est-elle en attente (délégation).';