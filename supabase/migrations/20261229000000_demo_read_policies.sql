-- Politiques de lecture pour le compte demo (owner fictif 00000000-0000-0000-0000-000000000001).
-- Le compte demo n'existe pas dans auth.users : il se connecte sans JWT (mode DEMO_MODE,
-- builds Debug uniquement). Les politiques owner_id = auth.uid() lui renverraient donc
-- zéro ligne. Ces politiques SELECT anonymes n'exposent QUE les lignes du owner demo
-- (jeu de données fictives : voir supabase/demo_seed.sql). Les politiques existantes
-- (owner_id = auth.uid() + email dans allowed_users) continuent de protéger les données réelles.

DROP POLICY IF EXISTS "tasks_demo_read" ON tasks;
DROP POLICY IF EXISTS "projects_demo_read" ON projects;
DROP POLICY IF EXISTS "contexts_demo_read" ON contexts;

CREATE POLICY "tasks_demo_read" ON tasks
    FOR SELECT
    USING (owner_id = '00000000-0000-0000-0000-000000000001'::uuid);

CREATE POLICY "projects_demo_read" ON projects
    FOR SELECT
    USING (owner_id = '00000000-0000-0000-0000-000000000001'::uuid);

CREATE POLICY "contexts_demo_read" ON contexts
    FOR SELECT
    USING (owner_id = '00000000-0000-0000-0000-000000000001'::uuid);

-- Alignement des statuts des tâches demo cc/cd (Done) déjà appliqués en base.
UPDATE tasks SET status = 4
WHERE id IN ('00000000-0000-0000-0000-0000000000cc',
             '00000000-0000-0000-0000-0000000000cd');