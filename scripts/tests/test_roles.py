"""roles.py : SQL des roles poses par la livraison (jamais un mot de passe en clair)."""

from __future__ import annotations

import subprocess
import sys
import unittest

from support import DELIVERY, TemporaryDirectoryTestCase

OWNER = "owner_password_0000001"
API = "api_password_000000001"
WORKER = "worker_password_000001"


class RolesTests(TemporaryDirectoryTestCase):
    def run_roles(self, kind: str, **overrides: str) -> subprocess.CompletedProcess[str]:
        values = {"POSTGRES_USER": "dbd_recap", "POSTGRES_PASSWORD": OWNER,
                  "API_DB_PASSWORD": API, "WORKER_DB_PASSWORD": WORKER, **overrides}
        path = self.tmp / ".env"
        path.write_text("".join(f"{key}={value}\n" for key, value in values.items()), encoding="utf-8")
        return subprocess.run([sys.executable, "-X", "utf8", str(DELIVERY / "roles.py"), str(path), kind],
                              capture_output=True, text=True, encoding="utf-8", check=False)

    def sql(self, kind: str, **overrides: str) -> str:
        result = self.run_roles(kind, **overrides)
        self.assertEqual(0, result.returncode, result.stderr)
        for password in (OWNER, API, WORKER):
            self.assertNotIn(password, result.stdout)
        return result.stdout

    def test_owner_password_is_reset_from_the_dotenv(self) -> None:
        # POSTGRES_PASSWORD n'est lu par l'image qu'a l'initdb : sans cela, une rotation casse migrate.
        sql = self.sql("owner")
        self.assertRegex(sql, r"""ALTER ROLE "dbd_recap" WITH PASSWORD 'SCRAM-SHA-256\$4096:""")
        self.assertNotIn("SUPERUSER", sql)

    def test_owner_name_is_an_identifier_never_sql(self) -> None:
        result = self.run_roles("owner", POSTGRES_USER='x"; DROP ROLE dbd_recap; --')
        self.assertNotEqual(0, result.returncode)
        self.assertEqual("", result.stdout)

    def test_worker_role_reads_and_writes_data_only(self) -> None:
        sql = self.sql("worker")
        self.assertIn("CREATE ROLE dbd_recap_worker", sql)
        self.assertIn("NOSUPERUSER", sql)
        self.assertRegex(sql, r"CONNECTION LIMIT \d+")
        self.assertIn("GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO dbd_recap_worker", sql)
        self.assertIn('REVOKE ALL ON public."__EFMigrationsHistory" FROM dbd_recap_worker', sql)
        self.assertNotIn("TRUNCATE", sql)
        self.assertNotIn("default_transaction_read_only", sql)

    def test_api_role_stays_read_only(self) -> None:
        sql = self.sql("api")
        self.assertIn("default_transaction_read_only = on", sql)
        self.assertIn("GRANT SELECT ON ALL TABLES IN SCHEMA public TO dbd_recap_api", sql)
        self.assertNotIn("INSERT", sql)

    def test_a_missing_or_malformed_password_is_refused(self) -> None:
        for kind, variable in (("owner", "POSTGRES_PASSWORD"), ("worker", "WORKER_DB_PASSWORD")):
            with self.subTest(kind=kind):
                self.assertNotEqual(0, self.run_roles(kind, **{variable: "court"}).returncode)


if __name__ == "__main__":
    unittest.main()
