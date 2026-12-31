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

create or replace function public.set_updated_at()
returns trigger
language plpgsql
as $$
begin
    new.updated_at := now();
    return new;
end;
$$;

drop trigger if exists tasks_set_updated_at on public.tasks;
create trigger tasks_set_updated_at
    before update on public.tasks
    for each row execute function public.set_updated_at();

drop trigger if exists projects_set_updated_at on public.projects;
create trigger projects_set_updated_at
    before update on public.projects
    for each row execute function public.set_updated_at();

drop trigger if exists contexts_set_updated_at on public.contexts;
create trigger contexts_set_updated_at
    before update on public.contexts
    for each row execute function public.set_updated_at();