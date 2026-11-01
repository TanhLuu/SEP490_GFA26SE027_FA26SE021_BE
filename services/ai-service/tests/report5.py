"""Report 5 metadata for a unit test; mirrors the C# [UnitCase] attribute so one generator reads both."""


def unit_case(function, case, kind, *, pre="", input="", ret="", exception="None", log="None"):
    def mark(test):
        test.unit_case = dict(function=function, id=case, type=kind, pre=pre, input=input,
                              ret=ret, exception=exception, log=log)
        return test
    return mark
