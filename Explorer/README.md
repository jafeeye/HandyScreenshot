# Explorer

Explorer 是 HandyScreenshot 的資料夾瀏覽模組，專案和組件名稱均為 Explorer。
介面依指定截圖配置，使用無玻璃效果的深色標題與工具列、左側資料夾分頁，
以及 Windows 原生的白底資料夾檢視。

支援分頁排序、新增／重新命名／回收資料夾、置頂、清空目前資料夾、
檔案總管縮圖與檔案操作。截圖與圖片編輯透過事件交由 HandyScreenshot 執行。
截圖目的地會固定在發起截圖時選取的資料夾。

設定儲存於 LocalAppData/HandyScreenshot/Explorer/explorer.json。
首次使用讀取舊版 CaptureExplorer/Setting.xml 的儲存路徑、模式和分頁順序。
既有圖片仍使用原路徑。新安裝預設使用 Pictures/HandyScreenshot/Explorer。

此目錄為重新實作的模組。原 CaptureExplorer 專案、圖片素材、WebPaint、
網頁說明及其編譯組件均已移出建置與發行包。
相容讀取器中的舊目錄字串用來尋找既有使用者資料。
