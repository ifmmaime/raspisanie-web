BEGIN;
CREATE TABLE subjects (id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name varchar(100) NOT NULL UNIQUE);
CREATE TABLE teachers (id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name varchar(100) NOT NULL UNIQUE);
CREATE TABLE rooms (id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name varchar(30) NOT NULL UNIQUE);
CREATE TABLE lessons (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    date date NOT NULL,
    start_time time NOT NULL,
    end_time time NOT NULL CHECK (end_time > start_time),
    subject_id integer NOT NULL REFERENCES subjects,
    teacher_id integer NOT NULL REFERENCES teachers,
    room_id integer NOT NULL REFERENCES rooms
);
CREATE INDEX lessons_date_start_id ON lessons(date, start_time, id);
CREATE TABLE attendance (
    lesson_id integer PRIMARY KEY REFERENCES lessons ON DELETE CASCADE,
    is_present boolean NOT NULL
);
CREATE VIEW lesson_details AS
SELECT l.id, l.date, l.start_time, l.end_time,
       s.name AS subject,
       -- Русский поиск сохраняет регистронезависимость даже в БД с локалью C.
       translate(lower(s.name), 'АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ', 'абвгдеёжзийклмнопрстуфхцчшщъыьэюя') AS search_subject, t.name AS teacher, r.name AS room
FROM lessons l
JOIN subjects s ON l.subject_id = s.id
JOIN teachers t ON l.teacher_id = t.id
JOIN rooms r ON l.room_id = r.id;
COMMIT;
