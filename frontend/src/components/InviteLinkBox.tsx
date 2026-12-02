import { useState } from "react";
import { useTranslation } from "react-i18next";

// Dəvət bağlantısını göstərir və kopyalamağa imkan verir. Server bağlantını yalnız inkişaf rejimində qaytarır
// (SMTP olmadan axını sınamaq üçün); real mühitdə bağlantı yalnız e-poçta gedir.
export function InviteLinkBox({ link }: { link: string }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);

  async function copy() {
    await navigator.clipboard.writeText(link);
    setCopied(true);
    setTimeout(() => setCopied(false), 2000);
  }

  return (
    <div className="link-box">
      <span className="muted small">{t("common.inviteLink")}</span>
      <div className="link-row">
        <input readOnly value={link} onFocus={(e) => e.target.select()} aria-label={t("common.inviteLink")} />
        <button type="button" onClick={copy}>
          {copied ? t("common.copied") : t("common.copy")}
        </button>
      </div>
    </div>
  );
}
