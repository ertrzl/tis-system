import { useEffect, useRef, useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { api, ApiError } from "../api/client";
import type { CreateUserRequest, FacultyNode, ImportUsersResult, NewUserRole, PagedResult, UserItem } from "../api/types";
import { useAuth } from "../auth/useAuth";
import { AppShell } from "../components/AppShell";
import { InviteLinkBox } from "../components/InviteLinkBox";

const PAGE_SIZE = 20;
const emptyForm: CreateUserRequest = { role: "Student", studentNumber: "", groupId: null, firstName: "", lastName: "", email: "" };

interface GroupOption {
  id: number;
  label: string;
}

// Tələbənin qrupunu seçmək üçün açılan siyahı: "İxtisas · Qrup (qəbul ili)". Boş seçim = qrupa təyin edilməyib.
function GroupSelect({ value, groups, onChange }: { value: number | null; groups: GroupOption[]; onChange: (id: number | null) => void }) {
  const { t } = useTranslation();

  return (
    <label className="span-2">
      {t("users.group")}
      <select value={value ?? ""} onChange={(e) => onChange(e.target.value === "" ? null : Number(e.target.value))}>
        <option value="">{t("users.noGroup")}</option>
        {groups.map((g) => (
          <option key={g.id} value={g.id}>
            {g.label}
          </option>
        ))}
      </select>
    </label>
  );
}

// Nümunə CSV: BOM ilə yazılır ki, Excel Azərbaycan hərflərini düzgün açsın.
const CSV_TEMPLATE =
  "﻿role,studentNumber,firstName,lastName,email\n" +
  "Student,20250001,Leyla,Həsənova,leyla@universitet.az\n" +
  "Teacher,,Elnur,Quliyev,elnur@universitet.az\n";

// Admin: öz universitetinin istifadəçiləri (siyahı, əlavə etmə, CSV ilə toplu əlavə, dəvəti yenidən göndərmə).
// Server yalnız həmin universitetin qeydlərini qaytarır.
export function UsersPage() {
  const { t } = useTranslation();
  const { user: me } = useAuth();

  const [editing, setEditing] = useState<UserItem | null>(null);
  const [editForm, setEditForm] = useState<{ studentNumber: string; groupId: number | null; firstName: string; lastName: string; email: string }>({
    studentNumber: "", groupId: null, firstName: "", lastName: "", email: ""
  });
  const [groups, setGroups] = useState<GroupOption[]>([]);

  const [data, setData] = useState<PagedResult<UserItem> | null>(null);
  const [page, setPage] = useState(1);
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState(""); // tətbiq olunmuş axtarış (yazdıqca yox, göndərəndə dəyişir)
  const [reload, setReload] = useState(0); // dəyişəndə siyahı yenidən yüklənir
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<{ text: string; link: string | null } | null>(null);
  const [loading, setLoading] = useState(true);

  const [panel, setPanel] = useState<"none" | "add" | "import">("none");
  const [form, setForm] = useState<CreateUserRequest>(emptyForm);
  const [submitting, setSubmitting] = useState(false);

  const fileInput = useRef<HTMLInputElement>(null);
  const [importResult, setImportResult] = useState<ImportUsersResult | null>(null);

  useEffect(() => {
    const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
    if (search) params.set("search", search);

    api<PagedResult<UserItem>>(`/api/users?${params}`)
      .then((result) => {
        setData(result);
        setError(null);
      })
      .catch((err) => setError(err instanceof ApiError ? err.message : t("auth.networkError")))
      .finally(() => setLoading(false));
  }, [page, search, reload, t]);

  // Qrup seçimi üçün strukturdakı bütün qruplar (boşdursa siyahı boş qalır, xəta göstərilmir).
  useEffect(() => {
    api<FacultyNode[]>("/api/structure")
      .then((tree) =>
        setGroups(
          tree.flatMap((f) =>
            f.programs.flatMap((p) => p.groups.map((g) => ({ id: g.id, label: `${p.name} · ${g.name} (${g.admissionYear})` })))
          )
        )
      )
      .catch(() => setGroups([]));
  }, []);

  function showError(err: unknown) {
    setError(err instanceof ApiError ? err.message : t("auth.networkError"));
  }

  function handleSearch(event: FormEvent) {
    event.preventDefault();
    setLoading(true);
    setPage(1);
    setSearch(searchInput.trim());
  }

  function updateForm(field: keyof CreateUserRequest, value: string) {
    setForm((current) => ({ ...current, [field]: value }));
  }

  // "resent" = mövcud istifadəçiyə dəvət yenilənib (yeni istifadəçi əlavə olunmayıb): mesaj fərqli olmalıdır.
  function inviteNotice(user: UserItem, resent = false): { text: string; link: string | null } {
    const sent = user.inviteEmailSent;
    const key = resent ? (sent ? "users.resent" : "users.resentNotSent") : sent ? "users.inviteSent" : "users.inviteNotSent";
    return { text: t(key, { email: user.email }), link: user.inviteLink };
  }

  async function handleCreate(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setNotice(null);
    setSubmitting(true);

    try {
      // Tələbə nömrəsi yalnız tələbə üçündür: digər rollarda boş göndərilir.
      const body = { ...form, studentNumber: form.role === "Student" ? form.studentNumber : "", groupId: form.role === "Student" ? form.groupId : null };
      const created = await api<UserItem>("/api/users", { method: "POST", body });

      setNotice(inviteNotice(created));
      setForm({ ...emptyForm, role: form.role });
      setReload((n) => n + 1);
    } catch (err) {
      showError(err);
    } finally {
      setSubmitting(false);
    }
  }

  async function handleImport(event: FormEvent) {
    event.preventDefault();
    const file = fileInput.current?.files?.[0];
    if (!file) {
      setError(t("users.chooseFileFirst"));
      return;
    }

    setError(null);
    setNotice(null);
    setImportResult(null);
    setSubmitting(true);

    try {
      const body = new FormData();
      body.append("file", file);
      setImportResult(await api<ImportUsersResult>("/api/users/import", { method: "POST", body }));

      if (fileInput.current) fileInput.current.value = "";
      setReload((n) => n + 1);
    } catch (err) {
      showError(err);
    } finally {
      setSubmitting(false);
    }
  }

  async function handleResend(user: UserItem) {
    setError(null);
    setNotice(null);

    try {
      const updated = await api<UserItem>(`/api/users/${user.id}/invite`, { method: "POST" });
      setNotice(inviteNotice(updated, true));
    } catch (err) {
      showError(err);
    }
  }

  function startEdit(user: UserItem) {
    setError(null);
    setNotice(null);
    setPanel("none");
    setEditing(user);
    setEditForm({ studentNumber: user.studentNumber ?? "", groupId: user.groupId, firstName: user.firstName, lastName: user.lastName, email: user.email });
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  async function handleUpdate(event: FormEvent) {
    event.preventDefault();
    if (!editing) return;

    setError(null);
    setSubmitting(true);

    try {
      await api<UserItem>(`/api/users/${editing.id}`, { method: "PUT", body: editForm });
      setNotice({ text: t("users.updated"), link: null });
      setEditing(null);
      setReload((n) => n + 1);
    } catch (err) {
      showError(err);
    } finally {
      setSubmitting(false);
    }
  }

  // Silmək əvəzinə pasifləşdirilir: istifadəçi daxil ola bilmir, amma tarixçəsi qalır.
  async function toggleActive(user: UserItem) {
    if (user.isActive && !window.confirm(t("users.confirmDeactivate", { name: `${user.firstName} ${user.lastName}` }))) return;

    setError(null);
    setNotice(null);

    try {
      await api<UserItem>(`/api/users/${user.id}/status`, { method: "PUT", body: { isActive: !user.isActive } });
      setReload((n) => n + 1);
    } catch (err) {
      showError(err);
    }
  }

  function downloadTemplate() {
    const url = URL.createObjectURL(new Blob([CSV_TEMPLATE], { type: "text/csv;charset=utf-8" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = "istifadeciler-numune.csv";
    link.click();
    URL.revokeObjectURL(url);
  }

  return (
    <AppShell>
      <h1>{t("users.title")}</h1>

      <div className="toolbar">
        <button type="button" className={panel === "add" ? "active" : ""} onClick={() => setPanel(panel === "add" ? "none" : "add")}>
          + {t("users.add")}
        </button>
        <button type="button" className={panel === "import" ? "active" : ""} onClick={() => setPanel(panel === "import" ? "none" : "import")}>
          {t("users.importCsv")}
        </button>
      </div>

      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {notice && (
        <div className="notice" role="status">
          <p>{notice.text}</p>
          {notice.link && <InviteLinkBox link={notice.link} />}
        </div>
      )}

      {editing && (
        <section className="card">
          <h2>
            {t("users.edit")}: {editing.firstName} {editing.lastName} <span className="badge">{t(`roles.${editing.role}`)}</span>
          </h2>
          <form className="form-grid" onSubmit={handleUpdate}>
            {editing.role === "Student" && (
              <label className="span-2">
                {t("auth.studentNumber")}
                <input value={editForm.studentNumber} onChange={(e) => setEditForm({ ...editForm, studentNumber: e.target.value })} required />
              </label>
            )}
            {editing.role === "Student" && (
              <GroupSelect value={editForm.groupId} groups={groups} onChange={(id) => setEditForm({ ...editForm, groupId: id })} />
            )}
            <label>
              {t("users.firstName")}
              <input value={editForm.firstName} onChange={(e) => setEditForm({ ...editForm, firstName: e.target.value })} required />
            </label>
            <label>
              {t("users.lastName")}
              <input value={editForm.lastName} onChange={(e) => setEditForm({ ...editForm, lastName: e.target.value })} required />
            </label>
            <label className="span-2">
              {t("auth.email")}
              <input type="email" value={editForm.email} onChange={(e) => setEditForm({ ...editForm, email: e.target.value })} required />
            </label>
            <button type="submit" className="primary" disabled={submitting}>
              {submitting ? t("common.saving") : t("common.save")}
            </button>
            <button type="button" onClick={() => setEditing(null)}>
              {t("common.cancel")}
            </button>
          </form>
        </section>
      )}

      {panel === "add" && (
        <section className="card">
          <h2>{t("users.add")}</h2>
          <form className="form-grid" onSubmit={handleCreate}>
            <label>
              {t("dashboard.role")}
              <select value={form.role} onChange={(e) => updateForm("role", e.target.value as NewUserRole)}>
                <option value="Student">{t("roles.Student")}</option>
                <option value="Teacher">{t("roles.Teacher")}</option>
                <option value="Admin">{t("roles.Admin")}</option>
              </select>
            </label>
            {form.role === "Student" ? (
              <label>
                {t("auth.studentNumber")}
                <input
                  value={form.studentNumber}
                  onChange={(e) => updateForm("studentNumber", e.target.value)}
                  placeholder="20250001"
                  required
                />
              </label>
            ) : (
              <span />
            )}
            {form.role === "Student" && (
              <GroupSelect value={form.groupId} groups={groups} onChange={(id) => setForm((current) => ({ ...current, groupId: id }))} />
            )}
            <label>
              {t("users.firstName")}
              <input value={form.firstName} onChange={(e) => updateForm("firstName", e.target.value)} required />
            </label>
            <label>
              {t("users.lastName")}
              <input value={form.lastName} onChange={(e) => updateForm("lastName", e.target.value)} required />
            </label>
            <label className="span-2">
              {t("auth.email")}
              <input type="email" value={form.email} onChange={(e) => updateForm("email", e.target.value)} required />
            </label>
            <p className="muted small span-2">{t("users.addHint")}</p>
            <button type="submit" className="primary span-2" disabled={submitting}>
              {submitting ? t("common.saving") : t("users.addSubmit")}
            </button>
          </form>
        </section>
      )}

      {panel === "import" && (
        <section className="card">
          <h2>{t("users.importCsv")}</h2>
          <p className="muted small">{t("users.importHint")}</p>
          <form className="import-row" onSubmit={handleImport}>
            <input ref={fileInput} type="file" accept=".csv,text/csv" aria-label={t("users.chooseFile")} />
            <button type="submit" className="primary" disabled={submitting}>
              {submitting ? t("common.saving") : t("users.upload")}
            </button>
            <button type="button" onClick={downloadTemplate}>
              {t("users.downloadTemplate")}
            </button>
          </form>

          {importResult && (
            <div className="import-result">
              <p>
                <strong>{t("users.importSummary", { total: importResult.total, created: importResult.created, failed: importResult.failed })}</strong>
              </p>

              {importResult.failed > 0 && (
                <table>
                  <thead>
                    <tr>
                      <th>{t("users.row")}</th>
                      <th>{t("auth.email")}</th>
                      <th>{t("users.reason")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {importResult.rows
                      .filter((r) => !r.success)
                      .map((r) => (
                        <tr key={r.row}>
                          <td>{r.row}</td>
                          <td>{r.email || "—"}</td>
                          <td className="wrap">{r.error}</td>
                        </tr>
                      ))}
                  </tbody>
                </table>
              )}

              {importResult.rows.some((r) => r.inviteLink) && (
                <details>
                  <summary>{t("users.importLinks")}</summary>
                  {importResult.rows
                    .filter((r) => r.inviteLink)
                    .map((r) => (
                      <div key={r.row}>
                        <p className="small">{r.email}</p>
                        <InviteLinkBox link={r.inviteLink!} />
                      </div>
                    ))}
                </details>
              )}
            </div>
          )}
        </section>
      )}

      <form className="search-row" onSubmit={handleSearch}>
        <input
          type="search"
          value={searchInput}
          onChange={(e) => setSearchInput(e.target.value)}
          placeholder={t("users.searchPlaceholder")}
          aria-label={t("users.searchPlaceholder")}
        />
        <button type="submit">{t("users.search")}</button>
      </form>

      <section className="card table-card">
        {loading && !data ? (
          <p className="muted">{t("common.loading")}</p>
        ) : data && data.items.length === 0 ? (
          <p className="muted">{t("users.empty")}</p>
        ) : (
          data && (
            <table>
              <thead>
                <tr>
                  <th>{t("users.name")}</th>
                  <th>{t("auth.studentNumber")}</th>
                  <th>{t("auth.email")}</th>
                  <th>{t("users.group")}</th>
                  <th>{t("dashboard.role")}</th>
                  <th>{t("users.status")}</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {data.items.map((u) => (
                  <tr key={u.id}>
                    <td>
                      {u.firstName} {u.lastName}
                    </td>
                    <td>{u.studentNumber ?? "—"}</td>
                    <td>{u.email}</td>
                    <td>{u.groupName ?? "—"}</td>
                    <td>{t(`roles.${u.role}`)}</td>
                    <td>
                      {!u.isActive ? (
                        <span className="badge badge-off">{t("users.inactive")}</span>
                      ) : (
                        <span className={u.invitationPending ? "badge badge-wait" : "badge badge-ok"}>
                          {u.invitationPending ? t("users.pending") : t("users.active")}
                        </span>
                      )}
                    </td>
                    <td className="actions">
                      <button type="button" onClick={() => startEdit(u)}>
                        {t("users.edit")}
                      </button>{" "}
                      {u.isActive && u.invitationPending && (
                        <>
                          <button type="button" onClick={() => handleResend(u)}>
                            {t("users.resend")}
                          </button>{" "}
                        </>
                      )}
                      {/* Admin özünü pasif edə bilməz (server də bunu rədd edir) */}
                      {u.id !== me?.id && (
                        <button type="button" onClick={() => toggleActive(u)}>
                          {u.isActive ? t("users.deactivate") : t("users.activate")}
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )
        )}
      </section>

      {data && data.totalCount > 0 && (
        <div className="pager">
          <span className="muted">{t("users.total", { count: data.totalCount })}</span>
          <div className="pager-buttons">
            <button type="button" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
              {t("users.prev")}
            </button>
            <span>{t("users.page", { page: data.page, pages: Math.max(data.totalPages, 1) })}</span>
            <button type="button" disabled={!data.hasMore} onClick={() => setPage((p) => p + 1)}>
              {t("users.next")}
            </button>
          </div>
        </div>
      )}
    </AppShell>
  );
}
