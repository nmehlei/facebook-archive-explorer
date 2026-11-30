import { formatDate } from "@/lib/format";
import type { Translate } from "@/lib/i18n";
import type { ImportReport } from "@/lib/types";

export function Report({ t, locale, report }: { t: Translate; locale: string; report: ImportReport }) {
  const day = (value: string | null) => (value === null ? "–" : formatDate(Date.parse(value), locale));
  const years = Object.entries(report.messagesPerYear).sort(([a], [b]) => a.localeCompare(b));
  const most = Math.max(1, ...years.map(([, count]) => count));
  return (
    <div className="report">
      <dl>
        <div><dt>{t("chats")}</dt><dd>{report.chats.toLocaleString(locale)}</dd></div>
        <div><dt>{t("messages")}</dt><dd>{report.messages.toLocaleString(locale)}</dd></div>
        <div><dt>{t("attachments")}</dt><dd>{report.attachments.toLocaleString(locale)}</dd></div>
        <div><dt>{t("period")}</dt><dd>{day(report.first)} – {day(report.last)}</dd></div>
      </dl>
      {years.length > 0 && (
        <table aria-label={t("perYear")}>
          <tbody>
            {years.map(([year, count]) => (
              <tr key={year}>
                <th scope="row">{year}</th>
                <td className="bar"><span style={{ width: `${(count / most) * 100}%` }} /></td>
                <td className="count">{count.toLocaleString(locale)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {report.imports.length > 0 && (
        <>
          <h3>{t("downloads")}</h3>
          <ul className="downloads">
            {report.imports.map((download) => (
              <li key={download.id}>
                {t(`kind_${download.kind}`)}: {day(download.first)} – {day(download.last)}, {download.messages.toLocaleString(locale)} {t("messages")}
              </li>
            ))}
          </ul>
        </>
      )}
      {report.htmlImports > 0 && <p className="warning">{t("warnHtml")}</p>}
      {report.unreadImports > 0 && <p className="warning">{t("warnUnread")}</p>}
      {report.missingAttachments > 0 && <p className="warning">{t("warnMissing", { count: report.missingAttachments })}</p>}
      {report.unreadableFiles + report.skippedRecords + report.skippedEntries > 0 && (
        <p className="warning">
          {t("warnSkipped", { files: report.unreadableFiles + report.skippedEntries, records: report.skippedRecords })}
        </p>
      )}
      <p className="muted">{t("provisional")}</p>
    </div>
  );
}
