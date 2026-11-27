namespace NameForm.Application.Services;

/// <summary>
/// 서비스가 직접 막는 입력 오류 — 문구는 한국어로 시작하고 입력값을 담지 않는다(2026-11-27 BE-3 argument-exception-as-400).
/// 컨트롤러는 <b>이 타입만</b> 400 + 문구로 돌려준다. 그 밖의 <see cref="ArgumentException"/>(엔진 안의 ArgumentOutOfRange·ArgumentNull·
/// Dictionary 중복 키, 날짜 계산의 un-representable DateTime 등)은 입력 오류가 아니라 계산 오류라 500 + 고정 문구 + LogError 로 보낸다 —
/// 옛 컨트롤러는 ArgumentException 파생형을 모두 '입력 오류 400 + Warning'으로 돌려, 서버 버그가 영문 문구('(Parameter 't')')와
/// '입력한 내용을 확인' 안내로 나가고 오류 로그에 남지 않았다. /saju/elements 의 <see cref="SajuInputException"/> 와 같은 방식이다.
/// </summary>
public class InputValidationException : ArgumentException
{
    public InputValidationException(string message) : base(message) { }
}
