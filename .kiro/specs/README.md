# Kiro specs

`docs/requirements-ears.md`, `docs/design.md` and `docs/tasks.md` stay the source of truth for the product (T-01 to T-24 were built from them). The specs here cover work that was planned and built with Kiro's spec workflow, each in its own folder with `requirements.md`, `design.md` and `tasks.md`.

| Spec | Status | Covers |
|---|---|---|
| [requirement-traceability](requirement-traceability/requirements.md) | Done | T-25: script that lists requirements with no test |
| [property-based-testing](property-based-testing/requirements.md) | Done for Core; open for Query and Infrastructure | FsCheck properties for indicators, parsers, ROC dates and portfolio |
| [etf-dividends](etf-dividends/requirements.md) | Planned | T-27 / REQ-INS-7: last 12 months of ETF distributions and trailing yield |

Acceptance criteria in these specs cite the product requirement they verify, for example `(REQ-TA-1)`. The spec's own numbering ("Requirement 1.2") is local to the spec. `tools/check-traceability.ps1` reads only `docs/requirements-ears.md`, so a spec does not add requirement IDs.

---

## 繁體中文說明（zh-TW）

產品層級的總規格與第一階段至第五階段（`T-01` ～ `T-24`）仍以 `docs/requirements-ears.md`、`docs/design.md` 與 `docs/tasks.md` 為權威來源。`.kiro/specs/` 則存放後續透過 **Kiro Spec 工作流** 拆解規劃的三項專題（每個子目錄各含 `requirements.md`、`design.md`、`tasks.md`）：

| Spec 目錄 | 目前狀態 | 涵蓋內容與進度說明 |
|---|---|---|
| [`requirement-traceability`](requirement-traceability/requirements.md) | ✅ 已完成 | 對應 **T-25**：實作 `tools/check-traceability.ps1` 盤點無測試覆蓋的需求，目前全數 125 條需求已達 0 缺漏（117 條測試覆蓋 + 8 條列於 `docs/manual-verification.md`）。 |
| [`property-based-testing`](property-based-testing/requirements.md) | ✅ Core 完成；Query / Infrastructure 待擴充 | 以 FsCheck 建立技術指標、解析器、民國日期與投資組合的屬性測試（目前 Core 共 14 條性質，並以 `tools/mutation-check.ps1` 殺死 4/4 變異）。 |
| [`etf-dividends`](etf-dividends/requirements.md) | 📋 已規劃（待實作） | 對應 **T-27 / `REQ-INS-7`**：ETF 近 12 個月配息紀錄與殖利率；因尚未確認免費穩定資料源，第一項任務規劃為技術可行性探索（Spike）。 |

> **編號慣例備註**：Spec 內部的「Requirement 1.2」僅為該份 Spec 的局部編號，驗收標準會以括號引用產品總需求（例如 `(REQ-TA-1)`）。`tools/check-traceability.ps1` 只會掃描 `docs/requirements-ears.md`，因此新增 Spec 不會污染產品總需求清單。

