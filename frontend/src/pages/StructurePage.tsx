import { useEffect, useState, type FormEvent } from "react";
import { useTranslation } from "react-i18next";
import { api, ApiError } from "../api/client";
import type { DegreeLevel, FacultyNode } from "../api/types";
import { AppShell } from "../components/AppShell";

// Hansı növ qeyd əlavə/düzəliş olunur və API ünvanı.
type Kind = "faculty" | "department" | "program" | "group";
const ROUTES: Record<Kind, string> = { faculty: "faculties", department: "departments", program: "programs", group: "groups" };

interface Editor {
  kind: Kind;
  id: number | null;       // null = yeni qeyd
  parentId: number | null; // yeni qeyd üçün valideyn (fakültə və ya ixtisas)
  title: string;           // "Yeni qrup: Kompüter elmləri" kimi başlıq
  name: string;
  code: string;
  degree: DegreeLevel;
  durationYears: number;
  admissionYear: number;
}

const blank = (kind: Kind, parentId: number | null, title: string): Editor => ({
  kind, id: null, parentId, title, name: "", code: "", degree: "Bachelor", durationYears: 4, admissionYear: new Date().getFullYear()
});

// Admin: universitetin akademik strukturu. Fakültənin altında iki qol var: kafedralar (müəllim və fənlər üçün) və
// ixtisaslar (tələbə qrupları üçün). Hamısı bir sorğu ilə ağac kimi yüklənir.
export function StructurePage() {
  const { t } = useTranslation();

  const [tree, setTree] = useState<FacultyNode[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [editor, setEditor] = useState<Editor | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    api<FacultyNode[]>("/api/structure")
      .then((result) => {
        setTree(result);
        setError(null);
      })
      .catch((err) => setError(err instanceof ApiError ? err.message : t("auth.networkError")))
      .finally(() => setLoading(false));
  }, [reload, t]);

  function open(next: Editor) {
    setError(null);
    setEditor(next);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!editor) return;

    setError(null);
    setSubmitting(true);

    // Yaradanda valideynin id-si də göndərilir, düzəldəndə göndərilmir (valideyn dəyişmir).
    const parent =
      editor.id !== null ? {} : editor.kind === "department" || editor.kind === "program" ? { facultyId: editor.parentId } : editor.kind === "group" ? { programId: editor.parentId } : {};
    const fields =
      editor.kind === "program"
        ? { name: editor.name, code: editor.code, degree: editor.degree, durationYears: editor.durationYears }
        : editor.kind === "group"
          ? { name: editor.name, admissionYear: editor.admissionYear }
          : { name: editor.name };

    try {
      const path = `/api/structure/${ROUTES[editor.kind]}${editor.id !== null ? `/${editor.id}` : ""}`;
      await api(path, { method: editor.id !== null ? "PUT" : "POST", body: { ...parent, ...fields } });
      setEditor(null);
      setReload((n) => n + 1);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : t("auth.networkError"));
    } finally {
      setSubmitting(false);
    }
  }

  async function remove(kind: Kind, id: number, name: string) {
    if (!window.confirm(t("structure.confirmDelete", { name }))) return;

    setError(null);
    try {
      await api(`/api/structure/${ROUTES[kind]}/${id}`, { method: "DELETE" });
      setReload((n) => n + 1);
    } catch (err) {
      // Altında nəsə varsa server 409 qaytarır: "əvvəlcə alt bölmələri silin"
      setError(err instanceof ApiError ? err.message : t("auth.networkError"));
    }
  }

  const set = <K extends keyof Editor>(key: K, value: Editor[K]) => setEditor((current) => (current ? { ...current, [key]: value } : current));

  return (
    <AppShell>
      <h1>{t("structure.title")}</h1>
      <p className="muted">{t("structure.intro")}</p>

      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}

      <div className="toolbar">
        <button type="button" onClick={() => open(blank("faculty", null, t("structure.newFaculty")))}>
          + {t("structure.addFaculty")}
        </button>
      </div>

      {editor && (
        <section className="card">
          <h2>{editor.title}</h2>
          <form className="form-grid" onSubmit={handleSubmit}>
            <label className={editor.kind === "program" ? "span-2" : "span-2"}>
              {t("structure.name")}
              <input value={editor.name} onChange={(e) => set("name", e.target.value)} required autoFocus />
            </label>

            {editor.kind === "program" && (
              <>
                <label>
                  {t("structure.code")}
                  <input value={editor.code} onChange={(e) => set("code", e.target.value)} placeholder="060601" />
                </label>
                <label>
                  {t("structure.degree")}
                  <select value={editor.degree} onChange={(e) => set("degree", e.target.value as DegreeLevel)}>
                    <option value="Bachelor">{t("structure.degrees.Bachelor")}</option>
                    <option value="Master">{t("structure.degrees.Master")}</option>
                    <option value="Doctorate">{t("structure.degrees.Doctorate")}</option>
                  </select>
                </label>
                <label>
                  {t("structure.duration")}
                  <input type="number" min={1} max={8} value={editor.durationYears} onChange={(e) => set("durationYears", Number(e.target.value))} required />
                </label>
              </>
            )}

            {editor.kind === "group" && (
              <label>
                {t("structure.admissionYear")}
                <input type="number" value={editor.admissionYear} onChange={(e) => set("admissionYear", Number(e.target.value))} required />
              </label>
            )}

            <button type="submit" className="primary" disabled={submitting}>
              {submitting ? t("common.saving") : t("common.save")}
            </button>
            <button type="button" onClick={() => setEditor(null)}>
              {t("common.cancel")}
            </button>
          </form>
        </section>
      )}

      {loading ? (
        <p className="muted">{t("common.loading")}</p>
      ) : tree.length === 0 ? (
        <section className="card">
          <p className="muted">{t("structure.empty")}</p>
        </section>
      ) : (
        tree.map((faculty) => (
          <section key={faculty.id} className="card faculty">
            <div className="node-head">
              <h2>{faculty.name}</h2>
              <div className="node-actions">
                <button type="button" onClick={() => open({ ...blank("faculty", null, `${t("structure.edit")}: ${faculty.name}`), id: faculty.id, name: faculty.name })}>
                  {t("users.edit")}
                </button>
                <button type="button" onClick={() => remove("faculty", faculty.id, faculty.name)}>
                  {t("structure.delete")}
                </button>
              </div>
            </div>

            <div className="branches">
              {/* Kafedralar: müəllimlər və fənlər buraya bağlanacaq */}
              <div className="branch">
                <div className="node-head">
                  <h3>{t("structure.departments")}</h3>
                  <button type="button" onClick={() => open(blank("department", faculty.id, `${t("structure.newDepartment")}: ${faculty.name}`))}>
                    + {t("structure.add")}
                  </button>
                </div>
                <p className="muted small">{t("structure.departmentsHint")}</p>
                {faculty.departments.length === 0 && <p className="muted small">—</p>}
                <ul className="items">
                  {faculty.departments.map((d) => (
                    <li key={d.id}>
                      <span>{d.name}</span>
                      <span className="node-actions">
                        <button type="button" onClick={() => open({ ...blank("department", faculty.id, `${t("structure.edit")}: ${d.name}`), id: d.id, name: d.name })}>
                          {t("users.edit")}
                        </button>
                        <button type="button" onClick={() => remove("department", d.id, d.name)}>
                          {t("structure.delete")}
                        </button>
                      </span>
                    </li>
                  ))}
                </ul>
              </div>

              {/* İxtisaslar və onların qrupları: tələbələr buraya bağlıdır */}
              <div className="branch">
                <div className="node-head">
                  <h3>{t("structure.programs")}</h3>
                  <button type="button" onClick={() => open(blank("program", faculty.id, `${t("structure.newProgram")}: ${faculty.name}`))}>
                    + {t("structure.add")}
                  </button>
                </div>
                <p className="muted small">{t("structure.programsHint")}</p>
                {faculty.programs.length === 0 && <p className="muted small">—</p>}
                {faculty.programs.map((p) => (
                  <div key={p.id} className="program">
                    <div className="node-head">
                      <strong>
                        {p.name}
                        <span className="muted small">
                          {" "}
                          {p.code ? `· ${p.code} ` : ""}· {t(`structure.degrees.${p.degree}`)} · {t("structure.years", { count: p.durationYears })}
                        </span>
                      </strong>
                      <span className="node-actions">
                        <button
                          type="button"
                          onClick={() =>
                            open({
                              ...blank("program", faculty.id, `${t("structure.edit")}: ${p.name}`),
                              id: p.id, name: p.name, code: p.code ?? "", degree: p.degree, durationYears: p.durationYears
                            })
                          }
                        >
                          {t("users.edit")}
                        </button>
                        <button type="button" onClick={() => remove("program", p.id, p.name)}>
                          {t("structure.delete")}
                        </button>
                      </span>
                    </div>
                    <ul className="items nested">
                      {p.groups.map((g) => (
                        <li key={g.id}>
                          <span>
                            {g.name} <span className="muted small">· {g.admissionYear} · {t("structure.students", { count: g.studentCount })}</span>
                          </span>
                          <span className="node-actions">
                            <button
                              type="button"
                              onClick={() => open({ ...blank("group", p.id, `${t("structure.edit")}: ${g.name}`), id: g.id, name: g.name, admissionYear: g.admissionYear })}
                            >
                              {t("users.edit")}
                            </button>
                            <button type="button" onClick={() => remove("group", g.id, g.name)}>
                              {t("structure.delete")}
                            </button>
                          </span>
                        </li>
                      ))}
                      <li className="add-row">
                        <button type="button" onClick={() => open(blank("group", p.id, `${t("structure.newGroup")}: ${p.name}`))}>
                          + {t("structure.addGroup")}
                        </button>
                      </li>
                    </ul>
                  </div>
                ))}
              </div>
            </div>
          </section>
        ))
      )}
    </AppShell>
  );
}
