using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;
using UnityEditor;

namespace Lair.EditorTools
{
    //# Play 중 런 상점(RunShopPopup) 미리보기 진입점 — 메모리 전용 RunSession 만 만들며 MetaProfile 은 건드리지 않는다. 인자 없음.
    public static partial class PlayDriver
    {
        private const int RunShopPreviewCoins = 400;
        private const int RunShopMerchantMaxTries = 30;

        public static string ShowRunShopPreview()
        {
            if (EditorApplication.isPlaying == false)
                return NotPlaying;
            if (RunShopFlow.Presenter == null)
                return "NO PRESENTER";

            IRunShop shop = CreateRunShopPreview(out string error);
            if (shop == null)
                return error;

            RunShopFlow.Presenter.Open(shop, RunSession.Current, () => { });
            return "OK run shop";
        }

        public static string ShowRunShopPreviewMerchant()
        {
            if (EditorApplication.isPlaying == false)
                return NotPlaying;
            if (RunShopFlow.Presenter == null)
                return "NO PRESENTER";

            IRunShop shop = null;
            int tries = 0;
            while (tries < RunShopMerchantMaxTries)
            {
                ++tries;
                if (shop != null)
                {
                    shop.Close();
                }
                shop = CreateRunShopPreview(out string error);
                if (shop == null)
                    return error;
                if (shop.MerchantRelic != null)
                    break;
            }

            if (shop.MerchantRelic == null)
                return "NO MERCHANT after " + tries + " tries";

            RunShopFlow.Presenter.Open(shop, RunSession.Current, () => { });
            return "OK run shop merchant (tries=" + tries + ")";
        }

        //# 새 세션(Lemur/Nox/Hexia, 엽전 400)을 Current 로 세우고 상점을 연다. 실패하면 null + error.
        private static IRunShop CreateRunShopPreview(out string error)
        {
            error = null;
            RunDatabase db = RunDatabase.Current;
            if (db == null)
            {
                error = "NO RunDatabase";
                return null;
            }

            List<ERace> selected = new List<ERace> { ERace.Lemur, ERace.Nox, ERace.Hexia };
            RunSession session = RunSession.Start(selected, db);
            if (session == null)
            {
                error = "RunSession.Start failed";
                return null;
            }

            session.AddCoins(RunShopPreviewCoins);
            RunSession.Current = session;
            IRunShop shop = RunShopFlow.CreateShop(db, session);
            if (shop == null)
            {
                error = "CreateShop failed (no Shop data)";
            }
            return shop;
        }
    }
}
