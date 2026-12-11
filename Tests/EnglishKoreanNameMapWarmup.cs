using System.Runtime.CompilerServices;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 영한 이름 지도를 테스트가 돌기 전에 한 번 읽어 둔다.
/// <see cref="EnglishKoreanNameMap.GetMappings"/> 는 빈 목록을 공유 필드에 먼저 넣고 파일을 읽어, 첫 읽기와 동시에 온 호출이 빈 지도를 받는다 —
/// 나란히 도는 이중 이름 테스트가 드물게 0개를 보고 실패했다(2026-12-11, 같은 묶음 8번 중 3번). 테스트 쪽 받침일 뿐 로더의 첫 읽기 경쟁은 그대로 남아 있다.
/// </summary>
internal static class EnglishKoreanNameMapWarmup
{
    [ModuleInitializer]
    internal static void Load() => EnglishKoreanNameMap.GetMappings();
}
