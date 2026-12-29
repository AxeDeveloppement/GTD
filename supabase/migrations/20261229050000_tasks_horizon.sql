-- Horizon de planification GTD (Natural Planning Model) pour les tâches "Un jour / Peut-être"
alter table public.tasks
    add column if not exists horizon text default '';

comment on column public.tasks.horizon is 'Horizon GTD : this_week, this_month, this_year, someday. Vide = non planifié.';

-- Backfill idempotent : classer les tâches Sometime existantes par échéance
update public.tasks
set horizon = case
    when due_date is not null and due_date <= (current_date + interval '14 days') then 'this_week'
    when due_date is not null and due_date <= (current_date + interval '90 days') then 'this_month'
    when due_date is not null and due_date <= (date_trunc('year', current_date) + interval '1 year') then 'this_year'
    else 'someday'
end
where status = 3
  and horizon = '';