-- Демоданные для пустой схемы. Идентификаторы справочников назначает PostgreSQL.
BEGIN;
INSERT INTO subjects(name) VALUES ('Программная инженерия'), ('Базы данных'), ('Английский язык'), ('Математика');
INSERT INTO teachers(name) VALUES ('И. А. Зорин'), ('О. В. Петрова'), ('Е. С. Смирнова'), ('А. Н. Волков');
INSERT INTO rooms(name) VALUES ('А-101'), ('Б-203'), ('В-305'), ('Г-404');
INSERT INTO lessons(date, start_time, end_time, subject_id, teacher_id, room_id)
SELECT d::date, start_at::time, end_at::time, s.id, t.id, r.id
FROM (VALUES
 ('2026-10-23','10:00','11:30','Программная инженерия','И. А. Зорин','А-101'),
 ('2026-10-23','12:00','13:30','Базы данных','О. В. Петрова','Б-203'),
 ('2026-10-24','09:00','10:30','Английский язык','Е. С. Смирнова','В-305'),
 ('2026-10-24','11:00','12:30','Математика','А. Н. Волков','Г-404')
) AS demo(d,start_at,end_at,subject,teacher,room)
JOIN subjects s ON s.name=demo.subject JOIN teachers t ON t.name=demo.teacher JOIN rooms r ON r.name=demo.room
ORDER BY d, start_at;
INSERT INTO attendance SELECT id, subject='Программная инженерия' FROM lesson_details WHERE date='2026-10-23';
COMMIT;
