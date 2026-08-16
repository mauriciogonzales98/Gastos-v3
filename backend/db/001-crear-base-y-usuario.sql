-- Gestión de Gastos — creación de bases y usuario de aplicación.
-- Ejecutar una sola vez, como root:
--     mysql -u root -p < backend/db/001-crear-base-y-usuario.sql
--
-- IMPORTANTE (Principio IV de la constitución): este archivo está versionado.
-- Reemplazar el placeholder de abajo ANTES de ejecutarlo y NO commitear la contraseña real.
-- Un secreto que llegó a un commit se considera comprometido: se rota, no se borra del diff.

SET @clave = '<PONER_LA_CONTRASENA_ACA>';

-- Base de la aplicación.
CREATE DATABASE IF NOT EXISTS gestiongastos
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_0900_ai_ci;

-- Base de tests de integración (D-11): los tests corren contra MySQL real,
-- nunca contra el proveedor en memoria de EF Core.
CREATE DATABASE IF NOT EXISTS gestiongastos_test
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_0900_ai_ci;

-- Usuario de aplicación. Solo acceso local.
SET @sql = CONCAT('CREATE USER IF NOT EXISTS ''gestiongastos_app''@''localhost'' IDENTIFIED BY ''', @clave, '''');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @sql = CONCAT('CREATE USER IF NOT EXISTS ''gestiongastos_app''@''127.0.0.1'' IDENTIFIED BY ''', @clave, '''');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

-- Permisos: solo lo necesario para operar y para que EF Core aplique migraciones.
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, DROP, INDEX, ALTER, REFERENCES
  ON gestiongastos.*      TO 'gestiongastos_app'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, DROP, INDEX, ALTER, REFERENCES
  ON gestiongastos.*      TO 'gestiongastos_app'@'127.0.0.1';

GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, DROP, INDEX, ALTER, REFERENCES
  ON gestiongastos_test.* TO 'gestiongastos_app'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, DROP, INDEX, ALTER, REFERENCES
  ON gestiongastos_test.* TO 'gestiongastos_app'@'127.0.0.1';

FLUSH PRIVILEGES;

SELECT 'Bases gestiongastos y gestiongastos_test listas.' AS resultado;
