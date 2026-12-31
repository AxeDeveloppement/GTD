-- Phase 3 (sync incrémentale) : curseur updated_at sur les 3 tables GTD.
--
-- Un trigger BEFORE UPDATE maintient updated_at = now() à chaque écriture,
-- ce qui permet au SyncEngine client de ne télécharger que les lignes
-- modifiées depuis sa dernière synchronisation (GET ?updated_at=gt.…),
-- au lieu de rapatrier toutes les tables à chaque ouverture (garde-fou
-- egress pour le palier gratuit Supabase).
--
-- ⚠️ À appliquer sur le projet Supabase (dashboard → SQL Editor, ou
-- `supabase db push`). Non bloquant : tant que la migration n'est pas
-- appliquée, l'app dégradée vers le comportement phase 2 (rechargement
-- complet des collections).

alter table public.tasks
    add column if not exists updated_at timestamptz not null default now();

alter table public.projects
    add column if not exists updated_at timestamptz not null default now();

alter table public.contexts
    add column if not exists updated_at timestamptz not null default now();

-- Fonction de trigger SANS « or replace » ni DROP : l'éditeur Supabase
-- signale ces motifs comme « destructifs » (faux positif ici, le nom etant
-- neuf) et le DROP FUNCTION ci-dessous aurait de toute façon effacé la
-- fonction existante. Création simple : suffit à cette première application.
create function public.set_updated_at()
returns trigger
language plpgsql
as $$
begin
    new.updated_at := now();
    return new;
end;
$$;

create trigger tasks_set_updated_at
    before update on public.tasks
    for each row execute function public.set_updated_at();

create trigger projects_set_updated_at
    before update on public.projects
    for each row execute function public.set_updated_at();

create trigger contexts_set_updated_at
    before update on public.contexts
    for each row execute function public.set_updated_at();