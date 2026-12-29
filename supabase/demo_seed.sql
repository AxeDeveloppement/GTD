-- Jeu de données fictives pour le compte demo (owner 00000000-0000-0000-0000-000000000001)
-- Idempotent : ne fait rien si les données demo existent déjà.
-- Statuts (enum GtdStatus) : 0=Inbox, 1=NextAction, 2=Waiting, 3=Sometime, 4=Done, 5=Abandoned
-- NB : pas de statut "Agenda" — une tâche est à l'agenda si DueDate est renseigné.
DO $$
DECLARE
    demo uuid := '00000000-0000-0000-0000-000000000001';
    p_voyage uuid := '00000000-0000-0000-0000-0000000000a1';
    p_maison uuid := '00000000-0000-0000-0000-0000000000a2';
    p_travail uuid := '00000000-0000-0000-0000-0000000000a3';
    c_maison uuid := '00000000-0000-0000-0000-0000000000b1';
    c_bureau uuid := '00000000-0000-0000-0000-0000000000b2';
    c_ville uuid := '00000000-0000-0000-0000-0000000000b3';
BEGIN
    IF EXISTS (SELECT 1 FROM tasks WHERE owner_id = demo) THEN
        RAISE NOTICE 'Données demo déjà présentes, rien à faire.';
        RETURN;
    END IF;

    INSERT INTO contexts (id, name, color, owner_id) VALUES
        (c_maison,  'Maison',    '#4caeac', demo),
        (c_bureau,  'Bureau',    '#7b61ff', demo),
        (c_ville,   'Ville',     '#0ed88a', demo);

    INSERT INTO projects (id, name, description, color, status, owner_id) VALUES
        (p_voyage,  'Préparer un voyage',           'Organiser un séjour de rêve : billets, hébergement, valises.', '#a020f0', 1, demo),
        (p_maison,  'Rénover le salon',             'Peinture, ameublement et un peu de décor.',                    '#00ffff', 1, demo),
        (p_travail, 'Lancer le projet alpha',       'Cadrer le projet et préparer la présentation client.',          '#1cb8a8', 1, demo);

    INSERT INTO tasks (id, title, note, created_at, status, project_id, context_id, energy_level, estimated_time, due_date, owner_id) VALUES
        -- Inbox (0)
        ('00000000-0000-0000-0000-0000000000c1', 'Réfléchir au cadeau d''anniversaire de Léa', '', now() - interval '2 hours',  0, NULL, c_maison, 2, interval '30 minutes', NULL, demo),
        ('00000000-0000-0000-0000-0000000000c2', 'Noter les idées pour le blog',              '', now() - interval '1 hour',  0, NULL, NULL,       3, interval '0 minutes',  NULL, demo),
        -- Prochaines actions (1)
        ('00000000-0000-0000-0000-0000000000c3', 'Comparer les vols pour l''Italie',  'Escales directes plutôt que Paris.', now() - interval '3 days', 1, p_voyage, c_bureau, 4, interval '60 minutes', NULL, demo),
        ('00000000-0000-0000-0000-0000000000c4', 'Préparer le bureau pour la visio',   ' Ranger, tester le micro et la caméra.', now() - interval '1 day', 1, p_travail, c_bureau, 3, interval '45 minutes', now() + interval '2 days', demo),
        ('00000000-0000-0000-0000-0000000000c5', 'Commander un fauteuil de bureau',     ' Regarder les avis avant.', now() - interval '5 days', 1, p_maison, c_maison, 2, interval '30 minutes', NULL, demo),
        -- En attente (2)
        ('00000000-0000-0000-0000-0000000000c6', 'Attendre la réponse de l''assurance', ' Dossier envoyé la semaine dernière.', now() - interval '6 days', 2, p_maison, NULL, 1, interval '0 minutes', NULL, demo),
        ('00000000-0000-0000-0000-0000000000c7', 'Relancer le relieur pour le devis',   '', now() - interval '4 days', 2, p_travail, c_bureau, 2, interval '15 minutes', NULL, demo),
        -- Un jour / Peut-être (3)
        ('00000000-0000-0000-0000-0000000000c8', 'Apprendre le piano',                  ' Un tutoriel en ligne traîne dans les favoris.', now() - interval '10 days', 3, NULL, NULL, 3, interval '0 minutes', NULL, demo),
        ('00000000-0000-0000-0000-0000000000c9', 'Visiter l''exposition photo',          '', now() - interval '8 days', 3, NULL, c_ville, 2, interval '120 minutes', NULL, demo),
        -- Terminées (4) — avec échéance pour peupler aussi l'agenda
        ('00000000-0000-0000-0000-0000000000ca', 'Déjeuner avec Sam',                    ' Nouveau restaurant côté marché.', now() - interval '1 day', 4, NULL, c_ville, 3, interval '90 minutes', now() + interval '3 days', demo),
        ('00000000-0000-0000-0000-0000000000cb', 'Renouveller le permis',                 ' Prenons RDV en ligne.', now() - interval '12 days', 4, NULL, c_bureau, 2, interval '30 minutes', now() + interval '10 days', demo),
        ('00000000-0000-0000-0000-0000000000cc', 'Réserver le billet de train',           ' Voiture 12, fenêtre côté paysage.', now() - interval '7 days', 4, p_voyage, c_bureau, 2, interval '20 minutes', NULL, demo),
        ('00000000-0000-0000-0000-0000000000cd', 'Trier les livres de la bibliothèque',  '', now() - interval '9 days', 4, p_maison, c_maison, 1, interval '60 minutes', NULL, demo);

    RAISE NOTICE 'Données demo insérées.';
END $$;