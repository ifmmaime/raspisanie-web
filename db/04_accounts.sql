-- Выполняет команда --init-accounts. Параметры содержат готовые хеши и логин владельца.
CREATE TABLE users (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    login varchar(80) NOT NULL UNIQUE,
    password_hash text NOT NULL,
    role varchar(12) NOT NULL CHECK (role IN ('student', 'editor'))
);
INSERT INTO users(login, password_hash, role)
VALUES ('student', @student_hash, 'student'), ('editor', @editor_hash, 'editor');
ALTER TABLE attendance ADD COLUMN user_id integer REFERENCES users;
UPDATE attendance SET user_id = (SELECT id FROM users WHERE login = @owner);
ALTER TABLE attendance ALTER COLUMN user_id SET NOT NULL;
ALTER TABLE attendance DROP CONSTRAINT attendance_pkey;
ALTER TABLE attendance ADD PRIMARY KEY (user_id, lesson_id);
CREATE INDEX attendance_lesson_idx ON attendance(lesson_id);
