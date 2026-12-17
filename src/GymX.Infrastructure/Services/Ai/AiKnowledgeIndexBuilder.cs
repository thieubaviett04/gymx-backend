using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiKnowledgeIndexBuilder(
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository,
    IPenaltyRuleRepository penaltyRuleRepository,
    IGeminiClient geminiClient,
    IAiCacheStore cacheStore)
    : IAiKnowledgeIndexBuilder
{
    private static readonly TimeSpan CatalogCacheTtl = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan EmbeddingCacheTtl = TimeSpan.FromDays(7);

    public async Task<CachedKnowledgeIndex> GetOrBuildAsync(CancellationToken cancellationToken = default)
    {
        var cachedIndex = await cacheStore.GetAsync<CachedKnowledgeIndex>(AiConsultationDefaults.RagCatalogCacheKey, cancellationToken);
        if (cachedIndex is not null && cachedIndex.Chunks.Count > 0)
        {
            return cachedIndex;
        }

        var chunks = new List<AiKnowledgeChunk>(GetStaticPolicyChunks());
        var catalogBuilder = new StringBuilder();

        await AppendPackageChunksAsync(chunks, catalogBuilder, cancellationToken);
        await AppendTrainerChunksAsync(chunks, catalogBuilder, cancellationToken);
        await AppendMemberRuleChunksAsync(chunks, cancellationToken);

        var chunksWithEmbeddings = await PopulateEmbeddingsAsync(chunks, cancellationToken);
        var builtIndex = new CachedKnowledgeIndex(chunksWithEmbeddings, catalogBuilder.ToString().Trim());
        await cacheStore.SetAsync(AiConsultationDefaults.RagCatalogCacheKey, builtIndex, CatalogCacheTtl, cancellationToken);

        return builtIndex;
    }

    public Task InvalidateAsync(CancellationToken cancellationToken = default) =>
        cacheStore.RemoveAsync(AiConsultationDefaults.RagCatalogCacheKey, cancellationToken);

    private async Task AppendPackageChunksAsync(
        List<AiKnowledgeChunk> chunks,
        StringBuilder catalogBuilder,
        CancellationToken cancellationToken)
    {
        var packagesPage = await packageRepository.GetPackagesPagedAsync(
            null, null, PackageStatus.Active, null, null, 1, 50, enforceEffectiveDates: true, cancellationToken);

        if (packagesPage.Items.Count == 0)
        {
            return;
        }

        catalogBuilder.AppendLine("DANH SÁCH GÓI TẬP ĐANG BÁN TỪ CSDL (PackageId | Tên | Giá | Thời hạn | Thông tin từ CSDL):");
        var overviewLines = new List<string>();

        foreach (var pkg in packagesPage.Items)
        {
            var packageName = Regex.Replace(pkg.Name ?? string.Empty, @"\s+", " ").Trim();
            var durationLabel = pkg.DurationMonths > 0 ? $"{pkg.DurationMonths} tháng" : $"{pkg.DurationDays} ngày";
            var formattedPrice = pkg.TotalSessions is > 0 && pkg.Price <= 0
                ? "Tính theo đơn giá buổi của từng HLV khi đăng ký tại quầy"
                : string.Format(CultureInfo.GetCultureInfo("vi-VN"), "{0:N0} đ", pkg.Price);
            var ptInfo = pkg.TotalSessions is > 0
                ? $"Bao gồm {pkg.TotalSessions} buổi kèm HLV cá nhân 1-1."
                : "Gói tập hội viên theo kỳ hạn, không giới hạn lượt check-in trong ngày.";
            var categoryText = string.IsNullOrWhiteSpace(pkg.CategoryName) ? "Gói hội viên" : pkg.CategoryName.Trim();
            var rawDescription = string.IsNullOrWhiteSpace(pkg.Description)
                ? "Đang cập nhật"
                : Regex.Replace(pkg.Description, @"\s+", " ").Trim();

            chunks.Add(new AiKnowledgeChunk(
                $"pkg:{pkg.Id}",
                "PACKAGE",
                packageName,
                $"Nhóm: {categoryText}. Giá niêm yết: {formattedPrice} cho thời hạn {durationLabel}. {ptInfo} Mô tả từ CSDL: {rawDescription}"));

            var briefBenefit = pkg.TotalSessions is > 0
                ? $"{pkg.TotalSessions} buổi kèm HLV 1-1; {rawDescription}"
                : rawDescription;
            overviewLines.Add($"- {packageName}: {formattedPrice} / {durationLabel} — {briefBenefit}");
            catalogBuilder.AppendLine($"- {pkg.Id} | {packageName} | {formattedPrice} | {durationLabel} | {briefBenefit}");
        }

        chunks.Add(new AiKnowledgeChunk(
            "pkg:overview",
            "PACKAGE_OVERVIEW",
            "Tổng hợp bảng giá gói tập GymX",
            string.Join("\n", overviewLines)));
    }

    private async Task AppendTrainerChunksAsync(
        List<AiKnowledgeChunk> chunks,
        StringBuilder catalogBuilder,
        CancellationToken cancellationToken)
    {
        var trainers = await trainerRepository.GetActiveTrainersAsync(null, cancellationToken);
        if (trainers.Count == 0)
        {
            return;
        }

        catalogBuilder.AppendLine();
        catalogBuilder.AppendLine("DANH SÁCH HUẤN LUYỆN VIÊN (TrainerId | Tên | Chuyên môn | Kinh nghiệm | Đơn giá/buổi | Chứng chỉ):");
        var trainerOverviewLines = new List<string>();

        foreach (var trainer in trainers)
        {
            var trainerName = Regex.Replace(trainer.FullName ?? string.Empty, @"\s+", " ").Trim();
            var specialization = string.IsNullOrWhiteSpace(trainer.SpecializationName)
                ? "Huấn luyện viên cá nhân"
                : trainer.SpecializationName;
            var expYears = trainer.ExperienceYears > 0 ? trainer.ExperienceYears : 1;
            var sessionPriceLabel = trainer.PricePerSession > 0m
                ? string.Format(CultureInfo.GetCultureInfo("vi-VN"), "{0:N0} đ/buổi", trainer.PricePerSession)
                : "Đang cập nhật";
            var certs = trainer.VerifiedDocuments.Count > 0
                ? string.Join(", ", trainer.VerifiedDocuments.Select(doc => doc.DocumentName))
                : "Đang cập nhật";
            var bio = string.IsNullOrWhiteSpace(trainer.Description) ? string.Empty : $" Giới thiệu: {trainer.Description}";

            chunks.Add(new AiKnowledgeChunk(
                $"trainer:{trainer.Id}",
                "TRAINER",
                trainerName,
                $"Chuyên môn: {specialization}. Kinh nghiệm: {expYears} năm. Đơn giá buổi PT: {sessionPriceLabel}. Chứng chỉ xác minh: {certs}.{bio}"));

            trainerOverviewLines.Add($"- {trainerName} — {specialization}, {expYears} năm kinh nghiệm, {sessionPriceLabel}, Chứng chỉ: {certs}");
            catalogBuilder.AppendLine($"- {trainer.Id} | {trainerName} | {specialization} | {expYears} năm | {sessionPriceLabel} | {certs}");
        }

        chunks.Add(new AiKnowledgeChunk(
            "trainer:overview",
            "TRAINER_OVERVIEW",
            "Đội ngũ HLV và chứng chỉ xác minh tại GymX",
            string.Join("\n", trainerOverviewLines)));
    }

    private async Task AppendMemberRuleChunksAsync(List<AiKnowledgeChunk> chunks, CancellationToken cancellationToken)
    {
        var rulesPage = await penaltyRuleRepository.GetPenaltyRulesPagedAsync(
            null, null, PenaltyRuleStatus.Active, RuleTargetAudience.Member, null, 1, 20, cancellationToken);

        var memberRules = rulesPage.Items
            .Where(rule => string.Equals(rule.ViolationType, RuleTargetAudience.Member, StringComparison.OrdinalIgnoreCase))
            .Take(10)
            .ToList();

        if (memberRules.Count == 0)
        {
            return;
        }

        var rulesText = string.Join("\n", memberRules.Select(rule =>
            $"- {rule.Name}: {(string.IsNullOrWhiteSpace(rule.Description) ? "Áp dụng theo nội quy phòng tập." : rule.Description)}"));
        chunks.Add(new AiKnowledgeChunk("rules:member", "GYM_RULES", "Nội quy phòng tập GymX dành cho hội viên", rulesText));
    }

    private async Task<List<AiKnowledgeChunk>> PopulateEmbeddingsAsync(
        List<AiKnowledgeChunk> rawChunks,
        CancellationToken cancellationToken)
    {
        if (!geminiClient.IsConfigured || rawChunks.Count == 0)
        {
            return rawChunks;
        }

        var resolvedVectors = new float[rawChunks.Count][];
        var missingIndices = new List<int>();
        var missingTexts = new List<string>();
        var hashes = new string[rawChunks.Count];

        for (var index = 0; index < rawChunks.Count; index++)
        {
            var chunk = rawChunks[index];
            var combinedText = $"{chunk.Title}\n{chunk.Content}";
            var hash = AiTextSimilarity.ComputeSha256Hex(combinedText);
            hashes[index] = hash;

            var cachedVector = await cacheStore.GetAsync<float[]>($"{AiConsultationDefaults.EmbeddingCacheKeyPrefix}{hash}", cancellationToken);
            if (cachedVector is { Length: > 0 })
            {
                resolvedVectors[index] = cachedVector;
            }
            else
            {
                missingIndices.Add(index);
                missingTexts.Add(combinedText);
            }
        }

        const int batchSize = 40;
        for (var offset = 0; offset < missingTexts.Count; offset += batchSize)
        {
            var batchTexts = missingTexts.Skip(offset).Take(batchSize).ToList();
            var batchVectors = await geminiClient.EmbedBatchAsync(batchTexts, "RETRIEVAL_DOCUMENT", cancellationToken);

            for (var itemOffset = 0; itemOffset < batchVectors.Count; itemOffset++)
            {
                var targetIndex = missingIndices[offset + itemOffset];
                var vector = batchVectors[itemOffset];
                if (vector.Length > 0)
                {
                    resolvedVectors[targetIndex] = vector;
                    await cacheStore.SetAsync(
                        $"{AiConsultationDefaults.EmbeddingCacheKeyPrefix}{hashes[targetIndex]}",
                        vector,
                        EmbeddingCacheTtl,
                        cancellationToken);
                }
            }
        }

        return rawChunks
            .Select((chunk, index) => resolvedVectors[index] is { Length: > 0 } vec ? chunk with { Embedding = vec } : chunk)
            .ToList();
    }

    private static IReadOnlyList<AiKnowledgeChunk> GetStaticPolicyChunks() =>
    [
        new AiKnowledgeChunk(
            "static:club-info",
            "CLUB_INFO",
            "Thông tin chung, địa chỉ và giờ mở cửa GymX",
            "GymX Training Club tọa lạc tại 47 Nguyễn Đức Cảnh, Tương Mai, Hà Nội. Giờ mở cửa từ 05:30 đến 22:30 hàng ngày, từ Thứ 2 đến Chủ Nhật. Hotline lễ tân: 0334841260. Email: tbviet2004@gmail.com. Hoạt động theo mô hình Online-to-Offline: tìm hiểu và đặt lịch online, hoàn tất hợp đồng điện tử, thanh toán và FaceID trực tiếp tại quầy."),
        new AiKnowledgeChunk(
            "static:onboarding-o2o",
            "ONBOARDING",
            "Quy trình đăng ký gói tập, hợp đồng điện tử X.509, thanh toán VietQR và FaceID",
            "Quy trình đăng ký tại GymX gồm 4 bước: 1) Đặt lịch tư vấn trực tuyến trên website hoặc qua Trợ lý AI để chuyển về quầy lễ tân. 2) Tư vấn thể trạng, chọn gói tại quầy và ký hợp đồng điện tử qua liên kết bảo mật gửi riêng tới Email cá nhân, sau đó hệ thống tự động đóng dấu chữ ký số X.509 và gửi bản PDF lưu trữ kèm mã kiểm chứng SHA-256. 3) Thanh toán tiền mặt hoặc quét mã VietQR động qua cổng PayOS hiển thị trên màn hình phụ tại quầy, gói kích hoạt tự động ngay khi thanh toán thành công. 4) Chụp khuôn mặt FaceID tại quầy để check-in ra vào tự động không cần thẻ từ."),
        new AiKnowledgeChunk(
            "static:lifecycle-policies",
            "POLICY",
            "Chính sách thời hạn gói, vé ngày, bảo lưu, gia hạn, chuyển nhượng và hoàn hủy",
            "Gói theo kỳ hạn tính theo số tháng hoặc ngày với quy chuẩn 1 tháng bằng 30 ngày, không giới hạn số lượt check-in trong ngày khi gói đang hiệu lực; có bán vé lẻ theo ngày tại quầy lễ tân. Hội viên đang dùng gói cũ được bảo toàn quyền lợi và mức giá đến hết hợp đồng nếu phòng tập đổi bảng giá hoặc ngừng bán gói. Hỗ trợ bảo lưu tạm dừng gói đang hiệu lực; hỗ trợ gia hạn có ký phụ lục điện tử X.509 (riêng gói PT gia hạn theo số buổi nhân đơn giá buổi của HLV và thời hạn tự động tính theo tỷ lệ gói gốc); hỗ trợ chuyển nhượng gói đang hiệu lực có ký biên bản điện tử 2 bên qua Email giữa Bên chuyển nhượng và Bên nhận chuyển nhượng rồi GymX đóng dấu X.509, giá trị còn lại do 2 bên tự thỏa thuận còn phí thủ tục nộp cho phòng tập. Khi hủy hợp đồng, phòng tập xử lý minh bạch theo thực tế đã sử dụng, phí hủy và hoàn tiền nếu đủ điều kiện theo quy định tại quầy."),
        new AiKnowledgeChunk(
            "static:gym-rules-safety",
            "GYM_RULES",
            "Nội quy ra vào FaceID, trang phục, an toàn tập luyện và sức khỏe",
            "Hội viên check-in bằng khuôn mặt FaceID mỗi khi đến tập, lễ tân hỗ trợ thủ công nếu gặp lỗi nhận diện; nghiêm cấm cho mượn tài khoản hoặc dẫn người không có gói hay vé vào khu tập. Bắt buộc đi giày thể thao sạch, mặc trang phục thể thao gọn gàng, không cởi trần, không mặc đồ jeans hay đồ công sở; mang khăn cá nhân, lau máy sau khi dùng, không xả tạ mạnh và cất tạ đúng giá. Hội viên tự bảo quản tư trang cá nhân khi đến tập vì hiện phòng tập chưa hỗ trợ dịch vụ cho mượn tủ khóa; không hút thuốc hay dùng chất kích thích. Khách có bệnh lý tim mạch, huyết áp, xương khớp hoặc mang thai cần khai báo mục ghi chú sức khỏe khi lập hồ sơ."),
        new AiKnowledgeChunk(
            "static:pt-workflow",
            "PT_WORKFLOW",
            "Chính sách và quy trình tập luyện cùng HLV cá nhân",
            "Đội ngũ HLV tại GymX có chuyên môn riêng biệt và chứng chỉ hành nghề đã được kiểm duyệt công khai trên website. Lịch tập PT 1-1 được sắp xếp linh hoạt theo ca làm việc Sáng, Chiều hoặc Tối của HLV; hội viên cần báo trước sớm khi muốn dời hoặc hủy buổi để tránh mất buổi, toàn bộ tiến độ buổi tập được cập nhật trên hệ thống.")
    ];
}
